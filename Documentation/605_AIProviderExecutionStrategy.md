# 605 AI Provider Execution Strategy

Vendor Discovery now selects the enabled default AI Provider from AI Provider Management and executes provider-specific Web Search behavior behind one `WebSearchProvider` boundary.

- DeepSeek: Responses API function calling -> `search_web` -> Gemini native Google Search first, OpenAI native Web Search second, optional Google Custom Search third -> function output returned to DeepSeek for analysis.
- OpenAI: Responses API native `web_search` directly performs discovery and returns the normal Vendor Discovery JSON payload.
- Gemini: `generateContent` with native `google_search` grounding directly performs discovery; the response is normalized into the OpenAI-style response envelope already consumed by Vendor Discovery Worker.

Provider selection order:
1. Enabled `IsDefault=true` provider from `cfg.SystemSetting` group `AIProvider`.
2. If no default exists, lowest Priority enabled provider.
3. Before AI Provider Management initialization, configuration fallback: DeepSeek -> OpenAI -> Gemini.

The Vendor Discovery Worker no longer assumes the discovery provider is DeepSeek when displaying provider errors or estimating token cost. Token cost uses the managed per-provider input/output rates when available.

No database schema change is required.
