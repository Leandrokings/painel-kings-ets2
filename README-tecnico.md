# Painel Kings — ETS2

Programa de PC (Windows, arquivo único) para editar o save do Euro Truck Simulator 2
com botões de 1 clique: dinheiro, XP/habilidades e garagens.

**Feito por Leandro Kings**

## Como usar

1. Feche o ETS2 (o programa bloqueia a escrita com o jogo aberto).
2. Abra `PainelKingsETS2.exe` — ele procura o save sozinho
   (Steam Cloud `userdata\*\227300\remote\profiles\*\save\autosave\game.sii`
   ou `Documentos\Euro Truck Simulator 2\profiles`). Se não achar, use **Procurar…**.
3. Clique na ação desejada e confirme. Antes de cada escrita ele cria um backup
   `game.sii.bak-painel-<data-hora>` na mesma pasta do save.
4. **Restaurar backup** volta para o backup mais recente.

## O que cada botão faz

- **+100 mil / +1 milhão / Definir dinheiro…** — altera `money_account` (bloco `bank`).
- **XP e habilidades no máximo** — `experience_points` = 922.499 (nível 150, mesmo
  teto/cálculo do TS-SE-Tool) e as 12 habilidades do bloco `economy` no nível 6.
- **Comprar todas as garagens** — todas as garagens viram **Grande** (status 3,
  5 vagas), no estilo do TS-SE-Tool: `vehicles`/`drivers` ampliados para 5
  preservando os ocupantes atuais (ex.: o caminhão e o `driver.100` de Salzburg),
  vagas novas como `null`; `trailers` não é mexido.

## Formato do save

- Lê o save criptografado **ScsC** (AES-256-CBC + zlib + BSII) e também save em
  texto puro. A descriptografia usa a chave pública fixa da SCS.
- Grava de volta em **texto puro** (SiiNunit) — o jogo aceita e recriptografa
  no próximo salvamento dele. Escrita atômica (arquivo temporário + replace) e
  verificação relendo o arquivo após gravar.

## Estrutura

- `src/Core/BsiiDecoder.cs` — port fiel de `~/workspace/ets2-save/bsii.py`.
- `src/Core/SiiSaveFile.cs` — detecção do save, ScsC, backup, escrita atômica.
- `src/Core/SaveEditor.cs` — edições de texto (dinheiro, XP, habilidades, garagens).
- `src/MainForm.cs` — interface WinForms em pt-BR.
- `tests/` — suíte de testes (`run_tests.sh`): teste diferencial do decoder
  contra o Python de referência, round-trip ScsC com openssl e testes de edição
  sobre o save real decodificado.

## Build

```
dotnet publish PainelKingsETS2.csproj -c Release -r win-x64 --self-contained true -o publish
```

Valores de status de garagem conferidos no código-fonte do TS-SE-Tool-CE
(`Garages.GetStatusString` e `DataManipulation.PrepareGarages`):
0 = não comprada, 6 = minúscula (1 vaga), 2 = pequena (3 vagas), 3 = grande (5 vagas).
