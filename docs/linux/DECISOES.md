# Decisões técnicas — edição Linux do Nerd Launcher

Registro no estilo ADR (Architecture Decision Record). Cada decisão traz o contexto, as alternativas avaliadas
e **o fator que torna a escolha melhor** que as outras. Datas de suporte conferidas em 15/12/2026 nas páginas oficiais.

| # | Decisão | Fator decisivo (resumo) |
|---|---------|-------------------------|
| 001 | .NET 10 LTS | Único LTS com suporte vigente (até 14/11/2028); .NET 8 acabou em 10/11/2026 |
| 002 | Avalonia 12.2 | Única UI .NET com suporte oficial e ativo a desktop Linux, renderização própria (Skia) igual em toda distro |
| 003 | Projeto separado em `linux/` (núcleo portado) | Risco zero para o build Windows (`build.ps1` usa lista fixa de arquivos) |
| 004 | Pacote `tar.gz` self-contained + `install.sh` | Roda em qualquer distro glibc ≥ 2.27 sem root, sem FUSE e sem runtime instalado |
| 005 | Baseline glibc 2.27 (runtime da Microsoft, sem NativeAOT) | Medido: maior símbolo exigido é `GLIBC_2.27` → Ubuntu 18.04+, Debian 10+, Fedora 28+ |
| 006 | `InvariantGlobalization` (sem ICU) | Elimina a falha de inicialização mais comum do .NET em Linux (versão de libicu) |
| 007 | Fonte Inter embutida | Interface idêntica mesmo sem fontes do sistema instaladas |
| 008 | X11 nativo + Wayland via XWayland | XWayland vem ativo por padrão no GNOME/KDE; o próprio Minecraft (GLFW) usa X11 |
| 009 | Dados em `$XDG_DATA_HOME/RN Team/Nerd Launcher` | Padrão XDG e mesmo subcaminho do Windows (`%LOCALAPPDATA%\RN Team\Nerd Launcher`) |
| 010 | AES-256-GCM + chave 0600 no lugar do DPAPI | Funciona em toda distro, sem D-Bus/keyring, com o mesmo modelo de ameaça do DPAPI |
| 011 | Lock de instância única com `flock` | O kernel libera o lock se o launcher travar: nunca fica "lock órfão" |
| 012 | Java oficial da Mojang para Linux (verificado por SHA-1) | Versão exata que cada Minecraft exige (8/17/21/25), sem sudo, mesma confiança do Windows |
| 013 | Sem auto-update no MVP; RSA preservado para o futuro | Não inventamos chaves: o canal assinado depende da chave oficial da RN Team |
| 014 | Loaders: Vanilla, Fabric e Quilt agora; Forge/NeoForge depois | Fabric/Quilt são JSON + Maven (baixo risco); Forge exige portar os processors do instalador |
| 015 | HttpClient + System.Text.Json | `JavaScriptSerializer`/`System.Web.Extensions` não existem no .NET moderno |
| 016 | Testes em Docker (xUnit + autoteste + matriz de distros + lançamento real no Xvfb) | Prova a compatibilidade do *mesmo artefato* em várias distros sem tocar no PC do usuário |

---

## ADR-001 — Runtime: .NET 10 LTS

**Contexto.** A edição Windows usa .NET Framework 4.8 (só Windows). Para Linux é preciso um runtime moderno.

**Alternativas.**
- **.NET 8 LTS** — fim de suporte em **10/11/2026** (já encerrado; sem patches de segurança).
- **.NET 11 STS** — lançado em 10/11/2026, suporte até 14/11/2028; é STS e o ecossistema (Avalonia 12) mira `net10.0`/`net8.0`.
- **Mono + WinForms** — permitiria reaproveitar a UI, mas o Mono foi descontinuado pela Microsoft (passou ao WineHQ), não tem WPF nem WebView2, e WinForms no Mono é incompleto.
- **.NET 10 LTS** — lançado em 11/11/2025, suporte até **14/11/2028**, patch 10.0.16 (08/12/2026).

**Decisão.** .NET 10 LTS.

**Fator decisivo.** É o LTS vigente: mesma janela de suporte do .NET 11, porém com o ciclo de vida "long term"
que as bibliotecas (Avalonia, xUnit) usam como alvo principal. Fonte: https://dotnet.microsoft.com/platform/support/policy/dotnet-core

## ADR-002 — Interface: Avalonia 12.2.1

**Alternativas.**
- **Avalonia 11.3.23** — ainda recebe correções (09/11/2026), mas é a linha anterior; migrar para a 12 seria trabalho certo em breve.
- **GTK# / GtkSharp** — depende da versão do GTK3 instalada em cada distro; projeto com manutenção irregular.
- **.NET MAUI** — não tem suporte oficial a Linux desktop.
- **Uno Platform** — viável, mas mais pesado (modelo WinUI/XAML completo) para uma UI pequena.
- **Electron/web** — adicionaria Node/Chromium (~150 MB) e outra linguagem.

**Decisão.** Avalonia 12.2.1 (publicada em 01/12/2026, alvo `net10.0`), com Fluent Theme escuro e UI escrita em C# (sem XAML).

**Fator decisivo.** É a única UI .NET com suporte oficial e ativo a Linux desktop que desenha tudo com Skia
embutido no pacote: a interface fica igual em Ubuntu, Fedora ou Debian, sem depender da versão de GTK/Qt da distro.
A UI em C# puro evita o compilador XAML e deixa o código parecido com o estilo WinForms da edição Windows.

## ADR-003 — Estrutura: projeto separado em `linux/`, núcleo portado

**Alternativas.**
1. Compilar os mesmos `.cs` da raiz com `#if LINUX` — os arquivos misturam WinForms, DPAPI, `JavaScriptSerializer` e caminhos com `\\`; o `#if` se espalharia por quase tudo.
2. Refatorar o Windows para uma biblioteca `netstandard2.0` compartilhada — mexe no build `csc.exe`/`build.ps1` e no binário assinado do Windows.
3. **Projeto novo em `linux/`** com `NerdLauncher.Core` (lógica, sem UI), `NerdLauncher.Linux` (Avalonia) e testes.

**Decisão.** Opção 3. O núcleo foi **portado** do código Windows mantendo as mesmas regras de segurança
(lista de hosts HTTPS, sem redirecionamento, SHA-1 em tudo, limites de tamanho, `SafePath`, cache selado, validação do perfil do loader).

**Fator decisivo.** Risco zero para o Windows: o `build.ps1` compila uma **lista fixa** de arquivos da raiz, então nada em
`linux/` entra no executável Windows. O `profiles.json` mantém os mesmos campos, então dá para unificar o núcleo no futuro.

## ADR-004 — Distribuição: `tar.gz` self-contained + `install.sh`

**Alternativas.**
- **AppImage** — um arquivo só, mas precisa de `libfuse2`, que **não vem instalado** no Ubuntu 22.04/24.04; o usuário teria que rodar `apt install`.
- **Flatpak** — melhor opção a longo prazo (sandbox, Flathub), porém exige manifesto, runtime Freedesktop e revisão do Flathub.
- **.deb / .rpm** — um pacote por família de distro e precisa de `sudo`.
- **Snap** — só funciona bem no Ubuntu e tem inicialização lenta.
- **Framework-dependent** (exige .NET instalado) — poucas distros trazem .NET 10 nos repositórios.

**Decisão.** `nerd-launcher-<versão>-linux-x64.tar.gz` com o runtime .NET embutido (self-contained, ReadyToRun),
script `nerd-launcher`, `install.sh`/`uninstall.sh` (instalação por usuário em `~/.local`, atalho no menu) e `.sha256`.

**Fator decisivo.** É o único formato que roda **no mesmo arquivo** em qualquer distro x86-64 com glibc ≥ 2.27,
sem root, sem FUSE e sem instalar runtime. AppImage/Flatpak ficam como próximos passos (ver README).

## ADR-005 — Baseline de glibc: 2.27

**Contexto.** Binários nativos compilados numa distro nova exigem glibc nova e quebram nas antigas.

**Alternativas.** Compilar numa base antiga (Ubuntu 18.04/20.04); usar NativeAOT; gerar também `linux-musl-x64` (Alpine).

**Decisão.** Não compilamos código nativo próprio: o pacote usa o runtime pré-compilado da Microsoft (baseline glibc **2.27**,
documentado em `release-notes/10.0/supported-os.md`) e as libs nativas do SkiaSharp/HarfBuzz das dependências do Avalonia.
Sem NativeAOT, a distro do container de build não influencia o resultado.

**Fator decisivo.** Medido com `objdump -T` em todos os `.so` do pacote: o maior símbolo exigido é **`GLIBC_2.27`**.
Isso cobre Ubuntu 18.04+, Debian 10+, Fedora 28+, Mint 19+, Pop!_OS, openSUSE Leap 15+, RHEL/Alma/Rocky 8+.
Alpine (musl) fica fora do MVP.

## ADR-006 — Globalização: `InvariantGlobalization=true`

**Alternativas.** Depender da `libicu` do sistema (cada distro tem um nome/versão: libicu66, 70, 72, 74...);
embutir ICU (+~30 MB).

**Fator decisivo.** A falta de ICU é a causa mais comum de "app .NET não abre" em Linux. O launcher só exibe textos
em pt-BR e não precisa de ordenação/formatação sensível a cultura, então o modo invariante elimina essa dependência sem perda.

## ADR-007 — Fonte embutida (Inter)

**Fator decisivo.** Com `Avalonia.Fonts.Inter` a interface abre igual mesmo numa instalação mínima sem fontes.
O `fontconfig` continua necessário (Skia o usa), mas ele existe em toda distro desktop.

## ADR-008 — Servidor gráfico: X11, Wayland via XWayland

**Alternativas.** Backend Wayland nativo do Avalonia (ainda não é o padrão estável).

**Fator decisivo.** GNOME e KDE em Wayland já trazem XWayland ativo, e o próprio Minecraft (LWJGL/GLFW) usa X11 por padrão.
Assim launcher e jogo se comportam do mesmo jeito.

## ADR-009 — Onde guardar os dados (XDG)

**Alternativas.** `~/.nerdlauncher`, `~/.minecraft` (misturaria com o launcher oficial), pasta ao lado do executável.

**Decisão.**
- Dados: `$XDG_DATA_HOME/RN Team/Nerd Launcher` (padrão `~/.local/share/RN Team/Nerd Launcher`): `profiles.json`, `instances/<versão>/<id>`, `libraries`, `assets`, `runtime`, `trusted-cache`.
- Configuração sensível: `$XDG_CONFIG_HOME/RN Team/Nerd Launcher` (chave local, pasta 0700).
- `NERD_LAUNCHER_HOME` sobrescreve as duas (testes e modo portátil).

**Fator decisivo.** Segue a especificação XDG (backups e ferramentas da distro entendem) e usa **o mesmo subcaminho
do Windows**, então `profiles.json` e as pastas de instância têm a mesma estrutura nas duas edições.
A chave fica separada dos dados: copiar a pasta de dados para outra máquina não leva a chave junto.

## ADR-010 — Substituto do DPAPI

**Contexto.** No Windows, `ProtectedData` (DPAPI, escopo CurrentUser) protege a sessão Microsoft e o cache de metadados confiáveis.

**Alternativas.**
- **libsecret / Secret Service** (GNOME Keyring, KWallet) — precisa de D-Bus, de um chaveiro rodando e destravado; falha em sessões mínimas, containers e alguns WMs.
- **Arquivo 0600 em texto puro** — simples, mas o token ficaria legível em backups.
- **AES-256-GCM com chave aleatória por usuário em arquivo 0600** (`local.key`) — o "propósito" entra como dado associado, como a entropia do DPAPI.

**Decisão.** AES-256-GCM (`LocalProtector`). Sessão em `microsoft-session.dat` (0600), cache em `trusted-cache/*.dat`.

**Fator decisivo.** Funciona igual em qualquer distro, com ou sem chaveiro, e tem o **mesmo modelo de ameaça do DPAPI CurrentUser**:
protege contra outros usuários e contra cópia dos dados, não contra código rodando como o próprio usuário (nenhuma das alternativas protege disso).
libsecret pode virar um backend opcional depois.

## ADR-011 — Instância única: `flock`

**Alternativas.** Mutex nomeado (no .NET para Unix ele usa arquivos em `/tmp/.dotnet` que podem ficar para trás); socket/D-Bus.

**Fator decisivo.** `FileStream` com `FileShare.None` aplica `flock(LOCK_EX)`; o **kernel libera o lock** se o processo morrer,
então nunca existe lock órfão. A segunda execução mostra "O Nerd Launcher já está aberto nesta sessão" (testado no Xvfb).
O mesmo mecanismo protege a instalação (`installation.lock`), como no Windows.

## ADR-012 — Java

**Alternativas.** Exigir OpenJDK pelo `apt` (cada Minecraft precisa de uma versão: 1.16→8, 1.20.1→17, 1.21→21, 26.x→25);
baixar da API Adoptium.

**Decisão.** Igual ao Windows: baixa o runtime **oficial da Mojang** da chave `linux` do catálogo `java-runtime`,
confere cada arquivo por SHA-1, recusa arquivos/links não previstos e aplica o bit de execução indicado no manifesto.
Também aceita um Java do sistema (JAVA_HOME, PATH, `/usr/lib/jvm`, SDKMAN), validado lendo o cabeçalho **ELF x86-64** e o arquivo
`release` — sem executar nada, como o teste de PE x64 do Windows.

**Fator decisivo.** Garante a versão exata que cada Minecraft exige, sem sudo, com a mesma cadeia de confiança da edição Windows.

## ADR-013 — Atualizações assinadas

**Decisão.** O MVP Linux **não** tem auto-update. Não foi criada nenhuma chave nova. A verificação RSA-4096 do Windows
(`UpdateSignature.cs`) continua sendo o modelo: quando a RN Team publicar pacotes Linux assinados com a chave oficial,
o launcher Linux pode verificar o manifesto da mesma forma. Por enquanto a distribuição é pelo GitHub Releases + `.sha256`.

**Fator decisivo.** O instalador assinado do Windows troca um `.exe`; no Linux o pacote é uma pasta. Desenhar esse canal depende da chave
oficial e do processo de assinatura da RN Team (`Sign-UpdateManifest.ps1`) — inventar uma chave quebraria a cadeia de confiança.

## ADR-014 — Loaders

**Decisão.** Vanilla, Fabric e Quilt funcionam. Forge (1.20.1) e NeoForge (1.21.1) aparecem na lista quando vêm de um
`profiles.json` do Windows, mas o botão Jogar explica que ainda não rodam no Linux.

**Fator decisivo.** Fabric/Quilt são perfis JSON + bibliotecas Maven (port direto, já validado com download real).
Forge/NeoForge exigem executar e validar os *processors* do instalador (`ForgeLoaders.cs`), trabalho maior que merece PR próprio.

## ADR-015 — Rede e JSON

**Decisão.** `HttpClient` (`SocketsHttpHandler`, sem redirecionamento) e `System.Text.Json`, preservando as listas de hosts,
limites de tamanho/tempo e verificação SHA-1 do Windows. Downloads com até 3 tentativas e troca atômica do arquivo.

**Fator decisivo.** `HttpWebRequest` está obsoleto e `JavaScriptSerializer` não existe no .NET moderno.

## ADR-016 — Estratégia de testes

**Decisão.**
- `dotnet test`: 14 autotestes offline + 1 teste de integração com a rede (`NERD_NETWORK_TESTS=1`) que baixa de verdade o
  Minecraft 1.21.1, o Fabric e o Java 21 oficial Linux e confere o classpath (`:` como separador, natives `linux`, nada de Windows/ARM).
- O próprio binário tem `--self-test` (o usuário roda no Ubuntu dele sem SDK).
- `linux/docker/smoke-test.sh`: o **mesmo tar.gz** em Ubuntu 18.04/20.04/22.04/24.04, Debian 12 e Fedora 41 — autotestes, `ldd`,
  glibc máxima, UI no Xvfb com screenshot e teste da segunda instância.
- `linux/docker/game-launch-test.sh`: lança o Minecraft de verdade no Xvfb com Mesa llvmpipe (OpenGL por software).

**Fator decisivo.** Prova a compatibilidade do artefato final em várias distros, de forma reproduzível, sem GitHub Actions e
sem rodar nada na máquina do usuário.


---

# Importação de outros launchers (PR "importação no Linux")

Porta para Linux do `LauncherImport.cs` do PR #1 (Windows). Código em `linux/src/NerdLauncher.Core/Import/` e
`linux/src/NerdLauncher.Linux/ImportWindow.cs`.

| # | Decisão | Fator decisivo (resumo) |
|---|---------|-------------------------|
| 017 | Copiar (nunca mover/linkar) para pasta temporária + rename atômico | Único jeito de garantir a origem intacta em qualquer sistema de arquivos — provado por SHA-256 antes/depois |
| 018 | Copiar tudo menos uma lista de exclusão (igual ao PR #1) | Não perde dados de mods com pasta própria (journeymap, xaero, …); o que fica de fora é regenerável |
| 019 | Ler o `app.db` do Modrinth App com leitor SQLite gerenciado | Mantém a baseline glibc 2.27 (a `libe_sqlite3` exige 2.28) e nunca abre o banco para escrita |
| 020 | Links simbólicos: copia link de arquivo que aponta para dentro da origem; pula os demais | Nunca lê nada fora da pasta escolhida e o destino fica sem links |
| 021 | Nomes sem diferenciar maiúsculas na leitura; nomes conhecidos normalizados (`Mods`→`mods`) | O Minecraft no Linux só enxerga `mods` minúsculo; pastas de NTFS/Wine chegam com outra caixa |
| 022 | Forge/NeoForge importam com aviso, desmarcados por padrão | Mundos e configs já ficam prontos para quando o suporte chegar, sem o usuário importar algo que não roda sem perceber |
| 023 | Atalhos só para pastas padrão que existem (XDG, Flatpak, legado, Wine, discos montados) | Acha o `G:\CurseForge\Instances` do disco do Windows montado sem digitar caminho |
| 024 | Fixtures no formato real + autotestes no binário + matriz Docker | A mesma bateria roda no Ubuntu do usuário sem SDK (`--import-self-test`) |

## ADR-017 — Copiar, nunca mover

**Alternativas.**
- **Mover** a pasta — instantâneo, mas apaga a instância do outro launcher.
- **Hardlinks** — sem custo de espaço, mas o arquivo é o mesmo inode: quando o jogo grava um mundo/config, a origem muda junto.
- **Reflink (cópia COW)** — só existe em btrfs/XFS; em ext4 (padrão do Ubuntu) e em NTFS montado não funciona.
- **Link simbólico para a pasta original** — dois launchers abrindo os mesmos mundos = risco de corromper o save.
- **Cópia** para `instances/<versão>/<id>.import-xxxx` e `rename` para `instances/<versão>/<id>` no final.

**Decisão.** Cópia em pasta temporária + rename. Arquivos são abertos só para leitura (`FileAccess.Read`, compartilhados com o outro
launcher aberto); tamanho conferido depois de cada arquivo; cancelamento ou erro apagam a pasta temporária.

**Fator decisivo.** É a única opção que garante a origem intacta em qualquer sistema de arquivos. Os testes comparam SHA-256, data
de modificação e links de todos os arquivos da origem antes e depois (194 arquivos em cada distro): nenhum mudou.

## ADR-018 — Lista de exclusão em vez de lista de inclusão

**Alternativas.** Copiar só uma lista fixa (`mods`, `config`, `saves`…) ou copiar tudo menos o que é descartável.

**Decisão.** Igual ao PR #1: copia tudo, menos `logs`, `crash-reports`, `natives`, `downloads`, caches, `.mixin.out` e os metadados do
launcher de origem (`minecraftinstance.json`, `manifest.json`, `profile.json`, `modlist.html`, `usercache.json`, `session.lock`…).

**Fator decisivo.** Muitos mods guardam dados em pastas próprias na raiz da instância (mapas do JourneyMap/Xaero, schematics,
FancyMenu…); uma lista de inclusão perderia esses dados sem avisar. Tudo que fica de fora é recriado pelo jogo.

## ADR-019 — `app.db` do Modrinth App com leitor SQLite gerenciado

**Contexto.** O PR #1 lê `profile.json` em cada perfil. Conferindo o código do Modrinth App (`modrinth/code`, `packages/app-lib`),
esse arquivo é o formato **legado (até a versão 0.7)**: desde 2024 os perfis ficam no SQLite `app.db` (tabela `profiles`) e, desde
a migração de 06/2026, nas tabelas `instances` + `instance_content_sets`. No Linux o app fica em `~/.local/share/ModrinthApp`
(identificador Tauri `ModrinthApp`; o legado ficava em `~/.config/com.modrinth.theseus`). O banco usa WAL.

**Alternativas.**
- **Só `profile.json`** (como o PR #1) — não encontra nada no Modrinth App atual.
- **Microsoft.Data.Sqlite + `libe_sqlite3` empacotada** — testado: a biblioteca nativa exige `GLIBC_2.28` (`fcntl64`) em todas as
  versões 2.1.x; no Ubuntu 18.04 os 13 testes de importação falharam. Quebraria o ADR-005 e aumentaria o pacote.
- **`libsqlite3` do sistema** — o nome do `.so` varia e nem toda instalação mínima tem; P/Invoke frágil.
- **CLI `sqlite3`** — não vem instalada no Ubuntu desktop.
- **Leitor gerenciado mínimo** (`SqliteReader.cs`, ~300 linhas): cabeçalho, b-trees de tabela, registros, overflow, `sqlite_master` e
  WAL (só frames confirmados, com salt e checksum).

**Decisão.** Leitor gerenciado, só leitura, lendo `app.db` e `app.db-wal` com `FileShare.ReadWrite` (o Modrinth App pode estar aberto).
Os três formatos são aceitos (instances 2026, profiles 2024, profile.json legado). Se o banco estiver ilegível, os perfis aparecem
com o motivo e ainda dá para usar "Importar só mundos…".

**Fator decisivo.** É a única opção que lê o formato atual mantendo a baseline glibc 2.27 e sem nenhuma chance de escrita/lock
no banco do outro app. A correção é conferida contra o SQLite real nos testes xUnit (`SqliteReaderTests`): páginas de 512 B a 64 KiB,
WAL não checkpointado, 2.500 linhas com textos de até 20 KB (overflow), UTF-8 com emoji, `ALTER TABLE ADD COLUMN`.

## ADR-020 — Links simbólicos

**Alternativas.** Recusar a instância inteira ao achar um link (o Windows recusa reparse points); seguir todos os links; recriar os links no destino.

**Decisão.** A pasta escolhida pode ser um link (ex.: disco montado, `/home` no Fedora Silverblue) — o caminho real é resolvido.
Dentro dela: link de **arquivo** cujo destino real fica **dentro** da origem é copiado como arquivo comum; links de **pasta**,
links para **fora** da origem e links **quebrados** são pulados e listados no registro ("pulados por segurança").

**Fator decisivo.** Copia o que pertence à instância sem nunca ler arquivos de fora da pasta escolhida (um link para `~/.ssh` não vaza)
nem entrar em ciclo; recusar tudo bloquearia quem usa links para compartilhar mods, e recriar links deixaria o destino dependente da origem.

## ADR-021 — Maiúsculas e minúsculas

**Decisão.** Metadados e pastas (`minecraftinstance.json`, `Instances`, `profiles`, `saves`, `level.dat`, `app.db`) são procurados sem diferenciar
maiúsculas. No destino, nomes que o Minecraft conhece (`mods`, `config`, `saves`, `resourcepacks`, `options.txt`…) são gravados em minúsculas.
Se a origem tiver `Mods` **e** `mods`, as pastas são mescladas e um arquivo repetido mantém a primeira cópia (relatado). Acentos, espaços e
caminhos longos (testado com 1.423 caracteres) são mantidos. Nomes de mundo trocam só os caracteres proibidos no Windows, para a pasta continuar portátil.

**Fator decisivo.** ext4/btrfs diferenciam maiúsculas e o Minecraft só lê `mods` em minúsculo; pastas copiadas de NTFS/Wine chegam com
`Mods`/`Options.txt` e simplesmente não funcionariam.

## ADR-022 — Forge/NeoForge importados com aviso

**Alternativas.** Recusar (como faz com versões que o launcher não suporta) ou importar marcados por padrão.

**Decisão.** Forge 1.20.1 (47.x) e NeoForge 1.21.1 (21.1.x) — as mesmas combinações aceitas no Windows — aparecem **desmarcados** com aviso
amarelo; se marcados, são importados e o Jogar explica que ainda não rodam no Linux (igual às instâncias vindas do Windows no PR #2).
Combinações fora da regra (ex.: Forge 1.19.2) ficam travadas com o motivo em vermelho.

**Fator decisivo.** Os dados (mundos, configs, mods) já ficam no lugar certo para quando o suporte a Forge chegar, sem que o usuário
importe algo que não roda achando que vai jogar.

## ADR-023 — Atalhos para pastas padrão

**Decisão.** A tela mostra botões só para pastas que **existem**: Modrinth App (`$XDG_DATA_HOME/ModrinthApp`, Flatpak
`~/.var/app/com.modrinth.ModrinthApp/data/ModrinthApp`, legado `~/.config/com.modrinth.theseus`), CurseForge em `~/curseforge/minecraft/Instances`,
no Wine (`~/.wine/drive_c/users/<você>/curseforge/minecraft/Instances`) e em discos montados (`/media/<você>/*`, `/run/media/<você>/*`, `/mnt/*`,
procurando `CurseForge/Instances` e `Users/*/curseforge/minecraft/Instances`). Nada é criado. Qualquer outra pasta pode ser digitada ou escolhida.

**Fator decisivo.** O CurseForge não tem app nativo para Linux; o caso real (`G:\CurseForge\Instances` num disco do Windows) aparece como
`/media/<você>/<disco>/CurseForge/Instances` e vira um clique.

## ADR-024 — Testes da importação

**Decisão.**
- `ImportFixtures.cs` gera instâncias no formato real: `minecraftinstance.json` completo (com BOM, `baseModLoader`, `installedAddons`),
  `manifest.json` com `overrides`, `app.db` dos dois esquemas **gerados pelo SQLite real** (embutidos em base64 em
  `ImportFixtureDatabases.cs`, incluindo um WAL com transação ainda não checkpointada) e `profile.json` legado.
- 13 autotestes de importação no próprio binário (`--import-self-test`, também dentro de `--self-test` e do xUnit).
- `linux/docker/import-test.sh` em 6 distros: CLI, prova de origem intacta por SHA-256, "só mundos" e screenshots da tela no Xvfb.
- `linux/docker/import-prepare-test.sh`: importa a instância Fabric e confere que `--prepare --instance <id>` monta o lançamento com a
  pasta importada como `--gameDir`.

**Fator decisivo.** A mesma bateria roda no Ubuntu do usuário sem SDK e sem internet, e a matriz Docker prova o mesmo `tar.gz` em todas as distros.
