# 3.7　圖像理解、生成與編輯

三種語言的範例都會讀取[儀表板輸入圖](../../assets/dashboard-input.png)，請模型分析三個 UI 問題，再生成並編輯一張新圖。輸入檔位於儲存庫根目錄的 `assets/dashboard-input.png`。這是為本節繪製的合成儀表板，圖上的流量與延遲數值皆為虛構，可直接用於練習。

下列指令從儲存庫根目錄執行，擇一種語言即可。執行程式前，請在環境中設定 `OPENAI_API_KEY`。圖像理解、生成與編輯都會向 OpenAI API 發出實際請求，可能產生費用。

### Python

```sh
python3 -m venv .venv
.venv/bin/python -m pip install -r CH3/3-7-image-workflow/python/requirements.lock
.venv/bin/python CH3/3-7-image-workflow/python/main.py
```

### Node.js 20 以上

```sh
npm --prefix CH3/3-7-image-workflow/nodejs ci
node CH3/3-7-image-workflow/nodejs/index.mjs
```

### C#（.NET 10 SDK）

```sh
dotnet run --project CH3/3-7-image-workflow/csharp/Chapter37.csproj
```

在其他目錄啟動時，可把上述路徑換成絕對路徑。程式會依腳本或專案位置找到輸入圖。完成後，`dashboard-generated.png` 與 `dashboard-edited.png` 會出現在所選語言的範例目錄。
