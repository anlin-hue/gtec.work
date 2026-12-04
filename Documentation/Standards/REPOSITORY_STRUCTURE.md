# GTec.Procurix Repository Structure

## Repository root

- `.github/` — GitHub workflows and repository automation.
- `.config/` — repository-level .NET tool manifest.
- `scripts/` — deployment, maintenance, audit tools and engineering notes. Not part of Web runtime.
- `Documentation/` — project standards and technical documentation.
- `ThemeReference/metronic-9.5.0/demo1/` — read-only Metronic 9.5 UI reference; Development-only static route.
- `GTec.Application/`, `GTec.Domain/`, `GTec.Infrastructure/`, `GTec.Procurix.Web/` — application source projects.
- `CHANGELOG/`, `CHANGELOG.md`, `VERSION` — version/change history.

## GTec.Procurix.Web

Runtime Web project only. Do not place personal maintenance scripts under this project.

- `wwwroot/assets/` — Metronic 9.5 vendor area; do not edit vendor bundles directly.
- `wwwroot/css/`, `wwwroot/js/`, `wwwroot/images/`, `wwwroot/pwa/` — GTec-owned resources.
- `OperationManuals/` — operation documentation required by runtime/container publish checks.

## Git tracking

Track:

- `ThemeReference/`
- `Documentation/`
- `scripts/`
- `.config/`
- `GTec.Procurix.Web/wwwroot/`

Ignore:

- `.vs/`
- `bin/`
- `obj/`
- `*.csproj.user`
- local secret files (`appsettings.Local.json`, `.env*`)

## Docker context

Development/reference-only folders such as `ThemeReference/`, `Documentation/` and `scripts/` are excluded by `.dockerignore`. `GTec.Procurix.Web/OperationManuals` remains part of the Web project and is included in publish output.

## Secrets

`appsettings.example.json` documents expected configuration keys. Real credentials should migrate to local ignored configuration / environment variables / Secret Manager. Do not add new credentials to source-controlled files.
## Secrets standard

- Local Development: use `.NET User Secrets` for `ConnectionStrings:DefaultConnection`, `Authentication:Google:ClientSecret`, and `MailSettings:SenderPassword`.
- Cloud Run Test / Production: use separate Google Secret Manager secrets and inject them as `ConnectionStrings__DefaultConnection`, `Authentication__Google__ClientSecret`, and `MailSettings__SenderPassword`.
- Repository scripts must not contain plaintext passwords. Machine-only helper credentials use User environment variables.
- Migration is intentionally non-breaking: legacy plaintext values may remain temporarily until the new secret sources are verified, then must be removed in a dedicated cleanup version.

