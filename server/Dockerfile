# BuildIt VR 助教后端 —— 环境配置交付物
# 只容器化 FastAPI 服务；Ollama 模型在宿主机运行（由角色 C 在本机提供，见实施文档 §7），
# 容器通过 host.docker.internal 访问，不把 4.9GB 模型打进镜像。
FROM python:3.12-slim

WORKDIR /app

# 先装依赖，利用 Docker 层缓存（requirements 不变时跳过重装）
COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

# 复制应用代码（.dockerignore 已排除 .venv / __pycache__ / .env）
COPY app/ ./app/

# 容器内必须绑定 0.0.0.0，否则宿主机/Unity 客户端连不进来
ENV APP_HOST=0.0.0.0 \
    APP_PORT=8000 \
    OLLAMA_BASE_URL=http://host.docker.internal:11434 \
    PYTHONUNBUFFERED=1

EXPOSE 8000

CMD ["python", "-m", "uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000"]
