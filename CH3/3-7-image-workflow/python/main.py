import base64
import binascii
import os
from pathlib import Path

import openai
from dotenv import load_dotenv
from openai import OpenAI


PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"


def save_image(result, path: Path) -> None:
    if not result.data or not result.data[0].b64_json:
        raise RuntimeError("Image API 沒有回傳可寫入的 base64 圖片。")
    try:
        image_bytes = base64.b64decode(result.data[0].b64_json, validate=True)
    except (binascii.Error, ValueError) as error:
        raise RuntimeError("Image API 回傳了無效的 base64 圖片。") from error
    if not image_bytes.startswith(PNG_SIGNATURE):
        raise RuntimeError("Image API 回傳內容不是有效的 PNG。")
    path.write_bytes(image_bytes)


def run_image_request(operation):
    try:
        return operation()
    except openai.BadRequestError as error:
        if error.code != "moderation_blocked":
            raise
        request_id = getattr(error, "request_id", None) or "unknown"
        raise RuntimeError(
            "圖片請求被安全檢查阻擋，請修改提示或輸入圖片。"
            f"request_id={request_id}"
        ) from error


load_dotenv()
client = OpenAI(max_retries=2)
model = os.getenv("OPENAI_MODEL", "gpt-5.6-luna")
root = Path(__file__).resolve().parents[3]
image_path = root / "assets" / "dashboard-input.png"
generated_path = Path(__file__).with_name("dashboard-generated.png")
edited_path = Path(__file__).with_name("dashboard-edited.png")

base64_image = base64.b64encode(image_path.read_bytes()).decode("utf-8")

print(f"vision_model={model}")
print("image_model=gpt-image-2")
print()

vision = client.responses.create(
    model=model,
    instructions="請使用臺灣繁體中文，不要使用簡體中文。",
    input=[
        {
            "role": "user",
            "content": [
                {
                    "type": "input_text",
                    "text": "請列出這張 dashboard 最需要優先修正的三個 UI 問題。",
                },
                {
                    "type": "input_image",
                    "image_url": f"data:image/png;base64,{base64_image}",
                    "detail": "high",
                },
            ],
        }
    ],
    reasoning={"effort": "low"},
    text={"verbosity": "low"},
    max_output_tokens=1000,
)
if vision.status != "completed":
    details = getattr(vision, "incomplete_details", None)
    reason = getattr(details, "reason", None) or "unknown"
    raise RuntimeError(f"圖像理解回應未完成：{vision.status} ({reason})")

print("VISION ANALYSIS")
print(vision.output_text)

generated = run_image_request(
    lambda: client.images.generate(
        model="gpt-image-2",
        prompt=(
            "A clean light-theme SaaS analytics dashboard mockup for an AI developer tutorial. "
            "Use charts, metric tiles and a left sidebar. Use blank geometric placeholders for all labels. "
            "Do not render letters, words, numbers, logos, symbols or ideograms anywhere in the image."
        ),
        size="1024x1024",
        quality="low",
    )
)
save_image(generated, generated_path)
print(f"generate_request_id={getattr(generated, '_request_id', None) or 'not_available'}")

with generated_path.open("rb") as image_file:
    edited = run_image_request(
        lambda: client.images.edit(
            model="gpt-image-2",
            image=image_file,
            prompt=(
                "Keep the dashboard layout. Change the accent color to emerald green, increase chart contrast, "
                "and make the three top metric tiles more prominent. Keep every label as a blank shape. "
                "Do not add any letters, words, numbers, logos, symbols or ideograms."
            ),
            size="1024x1024",
            quality="low",
        )
    )
save_image(edited, edited_path)
print(f"edit_request_id={getattr(edited, '_request_id', None) or 'not_available'}")

print()
print(f"generated={generated_path.name}")
print(f"edited={edited_path.name}")
