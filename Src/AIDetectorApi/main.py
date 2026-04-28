import sys
import os

os.chdir('/app')
sys.path.insert(0, '/app')

from fastapi import FastAPI, UploadFile, File, HTTPException
import uvicorn
import io
import numpy as np
from PIL import Image, ExifTags
from pydantic import BaseModel
from typing import Optional

import torch
import torch.nn.functional as F
import torch.backends.cudnn as cudnn

# ---------------------------------------------------------------------------
# TruFor config — startup'ta yükle (singleton)
# ---------------------------------------------------------------------------
from config import update_config, _C as cfg
import argparse

_parser = argparse.ArgumentParser()
_parser.add_argument('-gpu',     '--gpu',     type=int, default=0)
_parser.add_argument('-in',      '--input',   type=str, default='')
_parser.add_argument('-out',     '--output',  type=str, default='')
_parser.add_argument('-save_np', '--save_np', action='store_true')
_parser.add_argument('opts', default=None, nargs=argparse.REMAINDER)
_args = _parser.parse_args([])
update_config(cfg, _args)
cfg.defrost()
cfg.TEST.MODEL_FILE = '/app/weights/trufor.pth.tar'
cfg.freeze()

# ---------------------------------------------------------------------------
# GPU / Device
# ---------------------------------------------------------------------------
USE_GPU = torch.cuda.is_available()
DEVICE  = 'cuda:0' if USE_GPU else 'cpu'
print(f"[Init] CUDA: {USE_GPU} | Device: {torch.cuda.get_device_name(0) if USE_GPU else 'CPU'}")

if USE_GPU:
    cudnn.benchmark     = cfg.CUDNN.BENCHMARK
    cudnn.deterministic = cfg.CUDNN.DETERMINISTIC
    cudnn.enabled       = cfg.CUDNN.ENABLED

# ---------------------------------------------------------------------------
# Model 1: TruFor — manipülasyon / splicing tespiti
# ---------------------------------------------------------------------------
print("[Init] TruFor yükleniyor...")
from models.cmx.builder_np_conf import myEncoderDecoder as confcmx

_ckpt   = torch.load(cfg.TEST.MODEL_FILE, map_location=torch.device(DEVICE), weights_only=False)
TRUFOR  = confcmx(cfg=cfg)
TRUFOR.load_state_dict(_ckpt['state_dict'])
TRUFOR  = TRUFOR.to(DEVICE)
TRUFOR.eval()
print(f"[Init] TruFor yüklendi. Backbone: {cfg.MODEL.EXTRA.BACKBONE}")

# ---------------------------------------------------------------------------
# Model 2: Organika/sdxl-detector — AI üretimi görüntü tespiti
# ---------------------------------------------------------------------------
print("[Init] Organika/sdxl-detector yükleniyor...")
from transformers import pipeline as hf_pipeline, AutoImageProcessor, AutoModelForImageClassification

_ORGANIKA_NAME = "Organika/sdxl-detector"
_org_processor = AutoImageProcessor.from_pretrained(_ORGANIKA_NAME)
_org_model     = AutoModelForImageClassification.from_pretrained(_ORGANIKA_NAME)
ORGANIKA = hf_pipeline(
    "image-classification",
    model=_org_model,
    image_processor=_org_processor,
    device=0 if USE_GPU else -1,
)
print("[Init] Organika/sdxl-detector yüklendi.")

app = FastAPI(title="AI Detector API")


# ---------------------------------------------------------------------------
# Response schema
# ---------------------------------------------------------------------------
class DetectionResult(BaseModel):
    is_ai_generated: bool
    is_manipulated: bool
    ai_score: float               # Organika: AI üretimi olasılığı (0-1)
    manipulation_score: float     # TruFor: manipülasyon skoru (0-1)
    combined_score: float         # birleşik skor
    label: str
    overall_risk: str
    tampered_pixel_ratio: Optional[float]
    metadata_flags: list[str]
    details: dict


# ---------------------------------------------------------------------------
# Yardımcı: EXIF metadata
# ---------------------------------------------------------------------------
def analyze_metadata(img: Image.Image) -> list[str]:
    flags = []
    try:
        exif_data = img._getexif() if hasattr(img, "_getexif") else None
    except Exception:
        exif_data = None

    if exif_data is None:
        flags.append("EXIF verisi yok")
        return flags

    tag_map  = {v: k for k, v in ExifTags.TAGS.items()}
    software = exif_data.get(tag_map.get("Software", 0), "")
    make     = exif_data.get(tag_map.get("Make", 0), "")
    model_v  = exif_data.get(tag_map.get("Model", 0), "")

    ai_kw = ["stable diffusion", "midjourney", "dall-e", "firefly",
             "generative", "diffusion", "gan", "adobe", "gemini"]
    for field, val in [("Software", software), ("Make", make), ("Model", model_v)]:
        if val and any(kw in str(val).lower() for kw in ai_kw):
            flags.append(f"{field}: AI aracı tespit edildi → {val}")

    if not make and not model_v:
        flags.append("Kamera bilgisi (Make/Model) eksik")

    return flags


# ---------------------------------------------------------------------------
# TruFor inference — dosyaya yazmadan direkt tensor
# ---------------------------------------------------------------------------
def run_trufor(img: Image.Image):
    arr    = np.array(img.convert("RGB"))
    tensor = torch.tensor(arr.transpose(2, 0, 1), dtype=torch.float) / 256.0
    rgb    = tensor.unsqueeze(0).to(DEVICE)

    with torch.no_grad():
        TRUFOR.eval()
        pred, conf, det, npp = TRUFOR(rgb)

    det_sig  = torch.sigmoid(det).item() if det is not None else 0.5
    pred_map = None
    if pred is not None:
        p = torch.squeeze(pred, 0)
        p = F.softmax(p, dim=0)[1]
        pred_map = p.cpu().numpy()

    return round(det_sig, 4), pred_map


# ---------------------------------------------------------------------------
# Organika inference
# ---------------------------------------------------------------------------
def run_organika(img: Image.Image) -> float:
    results = ORGANIKA(img)
    for r in results:
        if "artificial" in r["label"].lower() or "ai" in r["label"].lower():
            return round(r["score"], 4)
    # label "real" ise AI skoru = 1 - real_score
    top = max(results, key=lambda x: x["score"])
    if "real" in top["label"].lower() or "human" in top["label"].lower():
        return round(1.0 - top["score"], 4)
    return round(top["score"], 4)


# ---------------------------------------------------------------------------
# Ana endpoint
# ---------------------------------------------------------------------------
@app.post("/detect", response_model=DetectionResult)
async def detect(file: UploadFile = File(...)):
    if not file.content_type or not file.content_type.startswith("image/"):
        raise HTTPException(status_code=400, detail="Sadece görüntü dosyaları kabul edilir.")

    data = await file.read()
    file_kb = len(data) / 1024
    print(f"[Request] {file.filename} | {file_kb:.1f} KB | {file.content_type}")

    try:
        img = Image.open(io.BytesIO(data)).convert("RGB")
    except Exception:
        raise HTTPException(status_code=400, detail="Görüntü okunamadı.")

    orig_w, orig_h = img.width, img.height
    print(f"[Request] Boyut: {orig_w}x{orig_h}")

    # TruFor — VRAM OOM durumunda küçült
    try:
        print("[TruFor] Inference başlıyor...")
        manip_score, pred_map = run_trufor(img)
        print(f"[TruFor] Score: {manip_score}")
    except torch.cuda.OutOfMemoryError:
        torch.cuda.empty_cache()
        print("[TruFor] OOM! 1024px'e küçültülüyor...")
        img_s = img.copy()
        img_s.thumbnail((1024, 1024), Image.LANCZOS)
        manip_score, pred_map = run_trufor(img_s)
        print(f"[TruFor] Score (küçültülmüş): {manip_score}")

    # Organika
    try:
        print("[Organika] Inference başlıyor...")
        ai_score = run_organika(img)
        print(f"[Organika] AI score: {ai_score}")
    except Exception as e:
        print(f"[Organika] Hata: {e}")
        ai_score = 0.5

    # Birleşik skor: Organika %60, TruFor %40
    combined = round(ai_score * 0.60 + manip_score * 0.40, 4)
    print(f"[Result] combined={combined} | ai={ai_score} | manip={manip_score}")

    tampered_pixel_ratio = None
    if pred_map is not None:
        tampered_pixel_ratio = round(float((pred_map > 0.5).mean()), 4)

    metadata_flags = analyze_metadata(img)
    is_ai          = ai_score >= 0.50
    is_manip       = manip_score >= 0.50
    is_suspicious  = combined >= 0.50

    risk = "Low" if combined < 0.35 else ("Medium" if combined < 0.65 else "High")

    if is_ai and is_manip:
        label = "AI Üretimi + Manipüle Edilmiş"
    elif is_ai:
        label = "AI Üretimi"
    elif is_manip:
        label = "Manipüle Edilmiş"
    else:
        label = "Orijinal"

    return DetectionResult(
        is_ai_generated=is_ai,
        is_manipulated=is_manip,
        ai_score=ai_score,
        manipulation_score=manip_score,
        combined_score=combined,
        label=label,
        overall_risk=risk,
        tampered_pixel_ratio=tampered_pixel_ratio,
        metadata_flags=metadata_flags,
        details={
            "model_ai": "Organika/sdxl-detector",
            "model_manip": "TruFor (CVPR 2023)",
            "image_size": f"{orig_w}x{orig_h}",
            "gpu_used": str(USE_GPU),
            "device": DEVICE,
        }
    )


@app.get("/health")
def health():
    return {
        "status": "ok",
        "models": ["Organika/sdxl-detector", "TruFor (CVPR 2023)"],
        "gpu": USE_GPU,
        "device": torch.cuda.get_device_name(0) if USE_GPU else "CPU",
        "torch_version": torch.__version__,
    }


if __name__ == "__main__":
    uvicorn.run("main:app", host="0.0.0.0", port=8001, reload=False)
