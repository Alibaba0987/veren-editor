import os
import tempfile
import torch
import whisperx
from fastapi import FastAPI, File, Form, UploadFile
from fastapi.middleware.cors import CORSMiddleware
import uvicorn

app = FastAPI(title="VEREN Local WhisperX Aligner")

app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

DEVICE = "cuda" if torch.cuda.is_available() else "cpu"
COMPUTE_TYPE = "float16" if DEVICE == "cuda" else "int8"
MODEL_NAME = os.environ.get("VEREN_WHISPER_MODEL", "large-v3-turbo")

asr_model = None
align_cache = {}


def get_asr_model():
    global asr_model
    if asr_model is None:
        asr_model = whisperx.load_model(MODEL_NAME, DEVICE, compute_type=COMPUTE_TYPE)
    return asr_model


def get_align_model(lang_code):
    if lang_code not in align_cache:
        align_cache[lang_code] = whisperx.load_align_model(language_code=lang_code, device=DEVICE)
    return align_cache[lang_code]


@app.get("/health")
def health():
    return {"status": "ok", "device": DEVICE, "model": MODEL_NAME}


@app.post("/transcribe")
async def transcribe(file: UploadFile = File(...), language: str = Form(default="")):
    suffix = os.path.splitext(file.filename or "audio.wav")[1] or ".wav"
    with tempfile.NamedTemporaryFile(delete=False, suffix=suffix) as tmp:
        tmp.write(await file.read())
        tmp_path = tmp.name

    try:
        audio = whisperx.load_audio(tmp_path)
        model = get_asr_model()
        lang_arg = language.strip() or None
        result = model.transcribe(audio, batch_size=8, language=lang_arg)
        detected_lang = result.get("language") or lang_arg or "id"

        align_model, metadata = get_align_model(detected_lang)
        aligned = whisperx.align(
            result["segments"],
            align_model,
            metadata,
            audio,
            DEVICE,
            return_char_alignments=False,
        )

        words = []
        for seg in aligned.get("segments", []):
            for w in seg.get("words", []):
                text = str(w.get("word", "")).strip()
                if not text:
                    continue
                if "start" not in w or "end" not in w:
                    continue
                words.append(
                    {
                        "text": text,
                        "start": round(float(w["start"]), 3),
                        "end": round(float(w["end"]), 3),
                    }
                )

        return {"language": detected_lang, "words": words}
    finally:
        if os.path.exists(tmp_path):
            os.remove(tmp_path)


if __name__ == "__main__":
    uvicorn.run(app, host="127.0.0.1", port=8765)
