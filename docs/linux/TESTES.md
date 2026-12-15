# Testes realizados — edição Linux

Todos os testes rodaram em containers Docker numa máquina Linux de desenvolvimento (Debian 13, Docker 26.1),
sem GitHub Actions. Data: 15/12/2026. Pacote testado: `nerd-launcher-0.33.5-linux.1-linux-x64.tar.gz`
(52 MB, SHA-256 `953296bf6edfe8a6f61ee3220116c94d28881dc2341bf380aac7c7b157ab3534`).

## 1. Build + testes automatizados (`mcr.microsoft.com/dotnet/sdk:10.0`, SDK 10.0.405)

| Teste | Resultado |
|---|---|
| `dotnet test` — 14 autotestes offline + teste de rede | **15/15 aprovados** |
| Teste de rede (`NERD_NETWORK_TESTS=1`): baixa Minecraft 1.21.1 + Fabric + Java 21 oficial Linux e confere o classpath | **Aprovado** — classpath com `:`, natives `linux`, nenhum jar Windows/ARM |

## 2. Mesmo pacote em 6 distros (`linux/docker/smoke-test.sh`)

| Imagem | glibc da distro | `--self-test` | Dependências nativas (`ldd`) | Interface no Xvfb | 2ª instância bloqueada |
|---|---|---|---|---|---|
| ubuntu:18.04 | 2.27 | 14/14 | todas resolvidas | abriu | sim |
| ubuntu:20.04 | 2.31 | 14/14 | todas resolvidas | abriu | sim |
| ubuntu:22.04 | 2.35 | 14/14 | todas resolvidas | abriu | sim |
| ubuntu:24.04 | 2.39 | 14/14 | todas resolvidas | abriu | sim |
| debian:12 | 2.36 | 14/14 | todas resolvidas | abriu | sim |
| fedora:41 | 2.40 | 14/14 | todas resolvidas | abriu | sim |

Maior versão de glibc exigida pelos binários do pacote (`objdump -T`): **GLIBC_2.27**.

## 3. Lançamento real do jogo (`linux/docker/game-launch-test.sh`, ubuntu:22.04, Xvfb + Mesa llvmpipe)

`nerd-launcher --prepare 1.21.1 --loader fabric --launch` em modo offline:

- Java usado: runtime oficial Mojang `java-runtime-delta` (Java 21) baixado e verificado pelo launcher.
- Classpath: 65 entradas separadas por `:`.
- Log do jogo: `Loading Minecraft 1.21.1 with Fabric Loader 0.20.1`, `Setting user: NerdLinux`, `Backend library: LWJGL version 3.3.3`,
  texturas criadas e **menu principal renderizado** (screenshots aos 60 s e 120 s).
- Avisos esperados por estar num container sem áudio: narrador (`libflite`) indisponível e OpenAL sem dispositivo de som.
  Num Ubuntu desktop com som isso não acontece.

## 4. Instalação por usuário (ubuntu:24.04, usuário comum)

`install.sh` criou `~/.local/opt/nerd-launcher`, o link `~/.local/bin/nerd-launcher` e o atalho
`~/.local/share/applications/nerd-launcher.desktop`; `--version` e `--paths` funcionaram pelo link;
`uninstall.sh` removeu o programa e manteve os dados.

## O que não foi testado aqui

- Login Microsoft de ponta a ponta (precisa de navegador e de uma conta real) — o fluxo é o mesmo do Windows; a validação do retorno tem autoteste.
- Wayland nativo, placas de vídeo reais e áudio — dependem do Ubuntu do usuário.
