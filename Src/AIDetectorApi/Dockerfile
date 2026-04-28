FROM nvidia/cuda:11.8.0-cudnn8-runtime-ubuntu22.04

ENV DEBIAN_FRONTEND=noninteractive
ENV PYTHONUNBUFFERED=1
ENV HF_HOME=/app/models

RUN apt-get update && apt-get install -y \
    python3.11 python3.11-dev python3-pip \
    libgl1 libglib2.0-0 curl unzip wget \
    && rm -rf /var/lib/apt/lists/*

# pip upgrade
RUN python3.11 -m pip install --no-cache-dir --upgrade pip

# torch 2.6 + torchvision 0.21 — uyumlu çift, ayrı layer (cache)
RUN python3.11 -m pip install --no-cache-dir \
    torch==2.6.0 torchvision==0.21.0 \
    --index-url https://download.pytorch.org/whl/cu118

# diğer paketler
COPY requirements.txt .
RUN python3.11 -m pip install --no-cache-dir -r requirements.txt

WORKDIR /app

# TruFor kaynak kodu
RUN curl -sL https://github.com/grip-unina/TruFor/archive/refs/heads/main.zip -o /tmp/trufor.zip \
    && unzip -q /tmp/trufor.zip -d /tmp \
    && cp -r /tmp/TruFor-main/test_docker/src/* /app/ \
    && rm -rf /tmp/trufor.zip /tmp/TruFor-main

# TruFor model ağırlıkları
RUN curl -L https://www.grip.unina.it/download/prog/TruFor/TruFor_weights.zip -o /tmp/weights.zip \
    && unzip -q /tmp/weights.zip -d /app \
    && rm /tmp/weights.zip

COPY main.py .

EXPOSE 8001

CMD ["python3.11", "main.py"]
