# Guia para agentes — `building-blocks` (FIAP X)

Biblioteca .NET 8 compartilhada pelos serviços do sistema FIAP X. Pacote `building-blocks`. Org [`fiap-x-vcosta`](https://github.com/fiap-x-vcosta).

## Antes de mudar código

1. Perguntar antes de alterar um tipo público que os serviços vão referenciar.
2. Não criar host web nem API neste repositório.
3. **Git:** nunca commit/push direto em `main` — branch → PR → merge humano (ver [`.cursor/rules/git-workflow.mdc`](.cursor/rules/git-workflow.mdc)).
4. Naming: proibida a string que combina o produto com “videos” em camel/kebab/snake. Preferir `fiap-x`, `processamento`, `midia`, `frames`.
5. README autocontido na org — sem links para material fora do Git da org.
6. Canon de produto: [`fiap-x-vcosta/docs`](https://github.com/fiap-x-vcosta/docs).

## Layout

| Peça | Papel |
|------|--------|
| `src/BuildingBlocks` | Class library: Events, Messaging, Tracing, Http (Problem Details, Auth, Middleware, Logging) |
| `tests/UnitTests` | Testes unitários espelhando `src/` |
| `.github/workflows/ci.yml` | InspectCode + unit/Coverlet 80 + SonarCloud (quando existir) |
| `.github/workflows/publish.yml` | Pack/push GitHub Packages em push `main` (quando existir) |

Dependências de pacote com versão exata. Sem comentários narrativos em C#. Este repo **não** consome os reusables de `fiap-x-vcosta/actions`.

## Fora de escopo

Código de domínio de um serviço, host HTTP, Terraform de nuvem, Docker Compose e outbox/inbox (ADR 003 nos serviços).

## Comandos

```bash
dotnet restore building-blocks.sln
dotnet build building-blocks.sln -c Release
dotnet test tests/UnitTests/UnitTests.csproj -c Release \
  /p:CollectCoverage=true \
  /p:CoverletOutputFormat=cobertura \
  /p:CoverletOutput=../../test-results/coverage/coverage \
  /p:Threshold=80 \
  /p:ThresholdType=line%2Cbranch \
  /p:ThresholdStat=minimum
dotnet pack src/BuildingBlocks/BuildingBlocks.csproj -c Release -o artifacts
```
