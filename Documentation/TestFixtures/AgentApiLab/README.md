# Agent / API Lab Test Fixtures

這些 Fixture 用於 Local / Test 的免費 Parser 重播，不需要呼叫 DeepSeek / OpenAI。

建議驗證：
1. Responses API 正常 output_text。
2. Chat Completions 正常 content。
3. reasoning_content 與 content 分離。
4. 截斷 JSON。
5. 空 content / finish_reason=length。

正式 API 回傳可直接從 Agent / API Lab 的 Raw Response Accordion 複製後貼回 Parser 區重播。
