from fastapi import FastAPI, UploadFile, File, HTTPException
import uvicorn
import tempfile
import os
import shutil
import torch

from docling.document_converter import (
    DocumentConverter,
    PdfFormatOption,
    WordFormatOption,
    ImageFormatOption,
    ExcelFormatOption,
    PowerpointFormatOption,
    HTMLFormatOption,
)
from docling.datamodel.pipeline_options import (
    ThreadedPdfPipelineOptions,
    EasyOcrOptions,
)
from docling.datamodel.accelerator_options import AcceleratorDevice, AcceleratorOptions
from docling.datamodel.base_models import InputFormat
from docling.backend.pypdfium2_backend import PyPdfiumDocumentBackend
from docling.pipeline.simple_pipeline import SimplePipeline
from docling.pipeline.threaded_standard_pdf_pipeline import ThreadedStandardPdfPipeline
from docling.chunking import HybridChunker
from pydantic import BaseModel
from typing import List, Optional

app = FastAPI(title="Docling API")

USE_GPU = torch.cuda.is_available()
print(f"[Init] CUDA: {USE_GPU} | Device: {torch.cuda.get_device_name(0) if USE_GPU else 'CPU'}")

pipeline_options = ThreadedPdfPipelineOptions(
    accelerator_options=AcceleratorOptions(
        device=AcceleratorDevice.CUDA if USE_GPU else AcceleratorDevice.CPU,
    ),
    ocr_batch_size=4,
    layout_batch_size=64,
    table_batch_size=4,
)
pipeline_options.do_ocr = True
pipeline_options.do_table_structure = True
pipeline_options.do_picture_classification = False
pipeline_options.ocr_options = EasyOcrOptions(
    lang=["en", "tr"],
    force_full_page_ocr=True,
)

converter = DocumentConverter(
    allowed_formats=[
        InputFormat.PDF,
        InputFormat.IMAGE,
        InputFormat.DOCX,
        InputFormat.XLSX,
        InputFormat.PPTX,
        InputFormat.HTML,
        InputFormat.CSV,
        InputFormat.MD,
    ],
    format_options={
        InputFormat.PDF: PdfFormatOption(
            pipeline_cls=ThreadedStandardPdfPipeline,
            pipeline_options=pipeline_options,
            backend=PyPdfiumDocumentBackend,
        ),
        InputFormat.IMAGE: ImageFormatOption(),
        InputFormat.DOCX: WordFormatOption(pipeline_cls=SimplePipeline),
        InputFormat.XLSX: ExcelFormatOption(pipeline_cls=SimplePipeline),
        InputFormat.PPTX: PowerpointFormatOption(pipeline_cls=SimplePipeline),
        InputFormat.HTML: HTMLFormatOption(pipeline_cls=SimplePipeline),
    },
)

from transformers import AutoTokenizer

tokenizer = AutoTokenizer.from_pretrained("sentence-transformers/all-MiniLM-L6-v2")
chunker = HybridChunker(tokenizer=tokenizer, max_tokens=512)


class ChunkModel(BaseModel):
    text: str
    metadata: dict


class ConversionResponse(BaseModel):
    markdown: str
    chunks: Optional[List[ChunkModel]]
    metadata: dict
    has_text: bool


@app.post("/convert", response_model=ConversionResponse)
async def convert_document(file: UploadFile = File(...)):
    ext = os.path.splitext(file.filename)[1].lower() or ".pdf"

    with tempfile.NamedTemporaryFile(delete=False, suffix=ext) as tmp:
        shutil.copyfileobj(file.file, tmp)
        tmp_path = tmp.name

    try:
        print(f"[Convert] {file.filename}")
        result = converter.convert(tmp_path)
        doc = result.document
        markdown_content = doc.export_to_markdown()

        if not markdown_content.strip():
            return ConversionResponse(
                markdown="", chunks=None, has_text=False,
                metadata={"filename": file.filename, "format": ext, "chunk_count": 0},
            )

        raw_chunks = list(chunker.chunk(doc))
        formatted_chunks = [
            ChunkModel(text=text, metadata={"index": i, "source": file.filename})
            for i, chunk in enumerate(raw_chunks)
            if (text := chunker.contextualize(chunk).strip())
        ]

        if not formatted_chunks:
            return ConversionResponse(
                markdown=markdown_content, chunks=None, has_text=False,
                metadata={"filename": file.filename, "format": ext, "chunk_count": 0},
            )

        print(f"[Convert] {len(formatted_chunks)} chunk")
        return ConversionResponse(
            markdown=markdown_content,
            chunks=formatted_chunks,
            has_text=True,
            metadata={"filename": file.filename, "format": ext, "chunk_count": len(formatted_chunks)},
        )

    except Exception as e:
        import traceback
        traceback.print_exc()
        raise HTTPException(status_code=500, detail=str(e))

    finally:
        if os.path.exists(tmp_path):
            os.remove(tmp_path)


@app.get("/health")
async def health():
    return {"status": "ok", "gpu": USE_GPU}


if __name__ == "__main__":
    uvicorn.run(app, host="0.0.0.0", port=8000)
