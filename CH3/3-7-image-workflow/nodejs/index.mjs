import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import OpenAI, { toFile } from "openai";

const pngSignature = Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);

function saveImage(result, outputPath) {
  const base64 = result.data?.[0]?.b64_json;
  if (!base64) {
    throw new Error("Image API 沒有回傳可寫入的 base64 圖片。");
  }
  const imageBytes = Buffer.from(base64, "base64");
  if (imageBytes.length < pngSignature.length || !imageBytes.subarray(0, 8).equals(pngSignature)) {
    throw new Error("Image API 回傳內容不是有效的 PNG。");
  }
  fs.writeFileSync(outputPath, imageBytes);
}

async function runImageRequest(operation) {
  try {
    return await operation();
  } catch (error) {
    if (error?.code !== "moderation_blocked") throw error;
    const requestId = error?.request_id ?? "unknown";
    throw new Error(
      `圖片請求被安全檢查阻擋，請修改提示或輸入圖片。request_id=${requestId}`,
      { cause: error },
    );
  }
}

const client = new OpenAI({ maxRetries: 2 });
const model = process.env.OPENAI_MODEL ?? "gpt-5.6-luna";
const dirname = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(dirname, "../../..");
const imagePath = path.join(root, "assets", "dashboard-input.png");
const generatedPath = path.join(dirname, "dashboard-generated.png");
const editedPath = path.join(dirname, "dashboard-edited.png");
const base64Image = fs.readFileSync(imagePath, "base64");

console.log(`vision_model=${model}`);
console.log("image_model=gpt-image-2");
console.log();

const vision = await client.responses.create({
  model,
  instructions: "請使用臺灣繁體中文，不要使用簡體中文。",
  input: [
    {
      role: "user",
      content: [
        {
          type: "input_text",
          text: "請列出這張 dashboard 最需要優先修正的三個 UI 問題。",
        },
        {
          type: "input_image",
          image_url: `data:image/png;base64,${base64Image}`,
          detail: "high",
        },
      ],
    },
  ],
  reasoning: { effort: "low" },
  text: { verbosity: "low" },
  max_output_tokens: 1000,
});
if (vision.status !== "completed") {
  throw new Error(
    `圖像理解回應未完成：${vision.status} (${vision.incomplete_details?.reason ?? "unknown"})`,
  );
}

console.log("VISION ANALYSIS");
console.log(vision.output_text);

const generated = await runImageRequest(() => client.images.generate({
    model: "gpt-image-2",
    prompt: "A clean light-theme SaaS analytics dashboard mockup for an AI developer tutorial. Use charts, metric tiles and a left sidebar. Use blank geometric placeholders for all labels. Do not render letters, words, numbers, logos, symbols or ideograms anywhere in the image.",
    size: "1024x1024",
    quality: "low",
  }));
saveImage(generated, generatedPath);
console.log(`generate_request_id=${generated._request_id ?? "not_available"}`);

const edited = await runImageRequest(async () => client.images.edit({
    model: "gpt-image-2",
    image: await toFile(
      fs.readFileSync(generatedPath),
      "dashboard-generated.png",
      { type: "image/png" },
    ),
    prompt: "Keep the dashboard layout. Change the accent color to emerald green, increase chart contrast, and make the three top metric tiles more prominent. Keep every label as a blank shape. Do not add any letters, words, numbers, logos, symbols or ideograms.",
    size: "1024x1024",
    quality: "low",
  }));
saveImage(edited, editedPath);
console.log(`edit_request_id=${edited._request_id ?? "not_available"}`);

console.log();
console.log(`generated=${path.basename(generatedPath)}`);
console.log(`edited=${path.basename(editedPath)}`);
