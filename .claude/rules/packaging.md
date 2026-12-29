# Empacotamento NuGet

## Metadados obrigatórios (todo `.csproj` de `src/`)

- `PackageId` com prefixo `NetApiFlow` (`NetApiFlow`, `NetApiFlow.Dashboard`,
  `NetApiFlow.EntityFrameworkCore`, `NetApiFlow.MediatR`, `NetApiFlow.Storage.PostgreSql`,
  `NetApiFlow.Storage.SqlServer`, `NetApiFlow.Mcp`, `NetApiFlow.Testing`). Conferidos como livres
  no nuget.org antes do uso (tarefa 0.1; `NetApiFlow.Mcp` conferido pela Planejadora em
  2026-11-04, D-72; `NetApiFlow.Testing` conferido pela Planejadora em 2026-11-17, ADR-0022).
- `PackageReadmeFile`, `PackageIcon` (`docs/images/icon.png`, tarefa 0.7), `Description`,
  `PackageTags`, `PackageProjectUrl`, `RepositoryUrl`, `PackageLicenseExpression=MIT`. Vêm do
  `Directory.Build.props` da raiz e não se repetem por projeto: autor, licença, `RepositoryUrl`
  (`https://github.com/Douglasproglima/netapiflow`), `PackageProjectUrl` (o site em inglês,
  `https://douglasproglima.github.io/netapiflow-site/en/`: o site abre em português, e a página do
  pacote no nuget.org é em inglês) e um `PackageTags` padrão
  (`netapiflow;aspnetcore;tracing;observability;diagnostics`). `Description` é de cada `.csproj`,
  nunca herdada: é o texto que o nuget.org e o gerenciador de pacotes do Visual Studio mostram
  daquele pacote específico.
- `PackageReadmeFile` aponta para um `README.md` **do próprio pacote**
  (`src/<Pacote>/README.md`, curto, com link para o README principal do repositório), não o
  `README.md` da raiz diretamente: o NuGet exige o arquivo dentro do conteúdo empacotado.
- **`Description` e `PackageTags` são verificados de verdade, não só exigidos por escrito
  (D-174).** Os 8 pacotes publicados até a `0.4.4` saíram com a descrição placeholder do SDK
  ("Package Description") e sem `PackageTags`, apesar desta regra já exigir os dois desde a Fase
  0: ninguém notou porque nada falhava o build por causa disso. O alvo `VerifyPackageMetadata`
  (`src/Directory.Build.props`, `BeforeTargets="Pack"`) falha o `pack` quando `Description` está
  vazio ou é o literal "Package Description", ou quando `PackageTags` está vazio. Pacote novo
  sem os dois nunca chega a gerar `.nupkg`.
- **Pacote novo entra em `NetApiFlowOwnTypes`** (`src/NetApiFlow/Marking/NetApiFlowOwnTypes.cs`, D-244), a lista de nomes de assembly cujos tipos o `DecorateFlowTracked` e o `TrackFlowByConvention` nunca decoram. É lista de nomes e não prefixo `NetApiFlow`, porque o prefixo pegaria o `NetApiFlow.Tests`, cujos tipos os testes decoram de propósito. Um teste de guarda compara a lista com os `PackageId` de `src/`, então um décimo pacote que ficar de fora falha o CI.

## SourceLink e símbolos

- `PublishRepositoryUrl`, `EmbedUntrackedSources`, `ContinuousIntegrationBuild` (só quando
  `CI=true`), já definidos em `Directory.Build.props`.
- `.snupkg` habilitado (`IncludeSymbols`, `SymbolPackageFormat=snupkg`) em todo pacote.

## `NetApiFlow.Dashboard` especificamente

- UI Angular embutida via `EmbeddedResource` sobre `ClientApp/dist/` (ADR-0005). O pacote
  **nunca** pode sair sem a UI ou com UI desatualizada: CI falha o `pack` se `dist/` não existir
  (risco R-08, tarefa 5.5).
- Build do Angular roda via target MSBuild antes do `pack`, incremental por `Inputs`/`Outputs`
  (tarefa 5.1). Exige Node disponível no agente que roda `dotnet pack`.

## Build determinístico

- `Deterministic=true` (padrão do SDK), `ContinuousIntegrationBuild=true` só em CI (não em build
  local, para não quebrar o PathMap em debug local).

## `dotnet pack` de verificação nunca usa o número de versão real (D-153)

`tests/manual-verification/` empacota localmente pra provar algo contra o `.nupkg` de verdade,
não contra `ProjectReference`. Empacotar com o mesmo número de versão que será (ou já foi)
publicado contamina o cache global do NuGet (`~/.nuget/packages/<id>/<versão>/`): qualquer
`dotnet add package`/restore seguinte, nesta máquina, para essa combinação de id e versão, resolve
o build local, não o pacote real do nuget.org, **mesmo depois da publicação real acontecer**.
Sem suspeitar de nada, isso dá dois resultados errados possíveis: uma verificação acusando bug que
o pacote publicado não tem (falso vermelho), ou pior, confirmando limpo um pacote publicado que na
verdade está quebrado (falso verde, porque validou o build local sem perceber).

Aconteceu pelo menos duas vezes: na checagem do `0.4.0` e, de novo, na verificação do hotfix
`0.4.2` (D-153), mesma causa as duas vezes. Se encontrar o cache contaminado numa pasta
`<id>/<versão real>/`, apagar a pasta inteira antes de confiar em qualquer checagem feita contra
ela.

**O comando original da D-153 nunca funcionou neste repositório (D-174).**
`-p:VersionSuffix=verify` não faz nada aqui: `Directory.Build.props` fixa `<Version>`
diretamente, e o SDK só usa `VersionSuffix` pra compor `$(Version)` a partir de
`$(VersionPrefix)` quando `<Version>` **não** está setado. Confirmado reproduzindo
`dotnet msbuild src/NetApiFlow/NetApiFlow.csproj -getProperty:Version -p:VersionSuffix=verify
-p:TargetFramework=net10.0`: devolve o número real (`0.4.4`), não um sufixado. **Comando certo:
`-p:Version=<próxima>-verify.<n>`** (sobrescreve `<Version>` de verdade), nunca repetindo o mesmo
`<n>` numa mesma versão em avaliação.

**Pasta padrão do teste com o pacote real e a fonte de usuário removida (D-174, D-178).** Esse teste roda em
`tests/manual-verification/`, que já tem um `nuget.config` próprio: `<clear />` nas fontes, só
`nuget.org` mais `netapiflow-local` apontando pra `./local-nuget-feed` (caminho relativo, vale só
pra essa pasta), e `globalPackagesFolder` em `./local-packages`, fora do cache global da máquina.
Um deslize no número de versão contamina o cache daquela pasta, não o `~/.nuget/packages` do
resto. A fonte `netapiflow-local` que existia no `NuGet.Config` de usuário desta máquina foi
removida, junto com os builds locais `0.4.2` de número real que ocupavam o cache global. **Não
registrar de novo:** fonte nomeada no arquivo de usuário vale pra todo projeto da máquina, e a
isolação do teste vem do `nuget.config` da própria pasta. Teste com o pacote real fora de `tests/manual-verification/`
não tem esse `nuget.config` e volta a ter o risco da D-153: usa `-p:Version=<próxima>-verify.<n>`
mais `--source` com o caminho literal da pasta, nunca um nome registrado por `nuget add source -n`.

## Os satélites pedem o núcleo na versão exata (D-231)

A partir da `0.6.0`, todo pacote que depende de outro pacote do NetApiFlow o pede na faixa **exata** do mesmo release (`[0.6.0]`), nunca `>= 0.6.0`. O `pack` de uma `ProjectReference` gera `>=` por padrão, então a faixa exata é configurada e **conferida por um teste que lê o `.nuspec` empacotado**. Pacote novo que nascer com `>=` falha o teste.

Por quê: os pacotes são publicados juntos (D-01, ADR-0001), e o núcleo dá `InternalsVisibleTo` ao painel e ao `NetApiFlow.EntityFrameworkCore`. Os dois storages deixaram de precisar dele pelo ADR-0030, e o do EF Core é o item 163 da Fase 85, que mede se ele também pode sair (D-461). Com `>=`, quem atualiza só o núcleo pode cair em `MissingMethodException` com o satélite antigo, a mesma classe do D-140. Com a versão exata, a mistura aparece no `restore` e não na execução, com a ressalva medida abaixo.

Isto trava o nosso próprio núcleo ao mesmo release. **Não** sobe piso de dependência de terceiro (D-181). O README diz, na instalação, que os pacotes NetApiFlow se atualizam juntos.

**O que o NuGet faz com a faixa exata (medido na 58.8, D-287).** Só um sentido vira erro. Satélite mais novo que o núcleo dá `NU1605`, erro. Núcleo mais novo que o satélite, que é o caso de quem atualiza só o núcleo, dá `NU1608`, só aviso. Não se força o `NU1608` a erro por um arquivo de props dentro dos pacotes, porque isso mudaria o build de todo consumidor e pegaria também pacote de terceiro. Quem quiser o erro usa `WarningsAsErrors`, e o CHANGELOG diz isso. O que já foi publicado, até a `0.5.3`, mantém a faixa aberta e não ganha nada disto.

**O mecanismo depende de um alvo privado.** A faixa exata sai de um alvo em `src/Directory.Build.targets` que roda depois do `_GetProjectReferenceVersions`, e esse é um alvo interno do `pack` do NuGet, que um SDK futuro pode renomear. A rede é o teste do `.nuspec` (`scripts/nuspec-snapshot.mjs`), que o `release.yml` roda pelo `needs: real-package` do job de publicação: sem a faixa exata, o release para antes de publicar. Teste do `.nuspec` vermelho sem ninguém ter mexido no alvo é sinal de SDK novo.

## Release (ver também `docs/gitflow.md`)

- Os pacotes (9 atuais: `NetApiFlow`, `NetApiFlow.Dashboard`,
  `NetApiFlow.EntityFrameworkCore`, `NetApiFlow.MediatR`, `NetApiFlow.Mcp` desde D-72,
  `NetApiFlow.OpenTelemetry`, `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer`,
  `NetApiFlow.Testing` desde ADR-0022) são versionados e publicados juntos, na mesma tag
  `v<versao>` (D-01, ADR-0001).
- Publicação via **Trusted Publishing** (OIDC do GitHub Actions): sem API key do nuget.org
  guardada em secret do repositório. Configuração da política de Trusted Publishing no site do
  nuget.org é passo manual, fora do repositório, feito antes da primeira tag (tarefa 7.7).
