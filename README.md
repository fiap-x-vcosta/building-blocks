# building-blocks

Biblioteca .NET 8 compartilhada pelos serviços do sistema FIAP X. Pacote NuGet `building-blocks` publicado no GitHub Packages da org [`fiap-x-vcosta`](https://github.com/fiap-x-vcosta).

Canon de produto: [`docs`](https://github.com/fiap-x-vcosta/docs).

## Conteúdo

- Contratos de eventos de integração (envelope camelCase; catálogo em [`docs/eventos/`](https://github.com/fiap-x-vcosta/docs/tree/main/eventos)): `upload-video-atualizado`, `processamento-video-atualizado`, `cancelamento-solicitado`
- Pub/Sub (`IPubSubTransport`, publisher, worker) com propagação Datadog.Trace
- Problem Details (BCL + mapeamentos extras no host)
- `X-Service-Key` (`ServiceAuth:Key`)
- JWT RS256 (scheme `Usuario`; JWKS ou PEM pública)
- Serilog compact + sink Datadog opcional; middleware `X-Request-Id`

## Restore local

1. Crie um PAT com escopo `read:packages` (não commitar o token).
2. Autentique o feed da org:

```bash
dotnet nuget add source https://nuget.pkg.github.com/fiap-x-vcosta/index.json \
  --name github \
  --username SEU_USUARIO_GITHUB \
  --password SEU_PAT \
  --store-password-in-clear-text
```

3. No projeto consumidor (com `nuget.config` mapeando `building-blocks` → `github`):

```bash
dotnet add package building-blocks --version 1.0.0
dotnet restore
```

O `nuget.config` deste repositório já define o mapping: `building-blocks` só no feed `github`; demais pacotes em `nuget.org`.

`GooglePubSubTransport` usa `EmulatorDetection.EmulatorOrProduction`: com `PUBSUB_EMULATOR_HOST` aponta para o emulador; sem a variável, usa a GCP.

`EventPublisher` propaga automaticamente os atributos de filtro `etapa`, `resultado` e `status` a partir do `data` (além de `eventType` e do carrier Datadog). Outbox/inbox permanece nos serviços ([ADR 003](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/003-outbox-inbox.md)).

### JWT (scheme `Usuario`)

Configuração aberta a novos schemes (ex. `Admin`) sem mudar o loop de registro:

```json
{
  "Jwt": {
    "DefaultScheme": "Usuario",
    "Schemes": {
      "Usuario": {
        "Issuer": "https://autenticacao.exemplo",
        "Audience": "fiap-x",
        "JwksUrl": "https://autenticacao.exemplo/.well-known/jwks.json"
      }
    }
  },
  "ServiceAuth": {
    "Key": "shared-service-key"
  }
}
```

Policy: `UsuarioJwt` (ou `AuthPolicies.ForScheme("Admin")` → `AdminJwt`). Claim canônico do usuário: `sub`.

## Cobertura

```bash
dotnet test tests/UnitTests/UnitTests.csproj -c Release \
  /p:CollectCoverage=true \
  /p:CoverletOutputFormat=cobertura \
  /p:CoverletOutput=../../test-results/coverage/coverage \
  /p:Threshold=80 \
  /p:ThresholdType=line%2Cbranch \
  /p:ThresholdStat=minimum
```

Gate: ≥ 80% line e branch.

## CI / publish

- `CI`: InspectCode (warning = falha), unitários + Coverlet 80, SonarCloud (`fiap-x-vcosta_building-blocks`) — workflows em PRs posteriores
- `Publish` (push em `main`): `dotnet pack` + push para GitHub Packages
