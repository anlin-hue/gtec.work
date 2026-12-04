# 597 AI Provider Management

## Scope
- Add Admin > AI Provider management for OpenAI / ChatGPT, DeepSeek and Gemini.
- Provider configuration is stored in `cfg.SystemSetting` as JSON under `SettingGroup = AIProvider`; no schema change is required.
- API keys are never stored in the database. Runtime resolves environment variables first and then the existing configuration paths.
- Add provider API test action with the project-standard KTUI loading modal, elapsed timer and result modal.
- Test result reports provider/model, HTTP status, response, token usage, estimated USD cost, duration and test time.
- Token pricing is administratively editable per provider (input/cached input/output per 1M tokens).
- Only one provider can be marked as default.

## Secrets
- OpenAI: `OPENAI_API_KEY` or `OpenAI:ApiKey`
- DeepSeek: `DEEPSEEK_API_KEY` or `DeepSeek:ApiKey`
- Gemini: `GEMINI_API_KEY` or `Gemini:ApiKey`

## Notes
- 597 builds the management foundation only. Vendor Discovery is not switched to dynamic AI-provider routing in this release; that integration is a later step.
- Gemini pricing defaults to unconfigured because pricing depends on the selected model; enter the applicable current rates in the management page before relying on estimated cost.
