# 📖 Documentação dos Sistemas de Gameplay

Documentação técnica dos sistemas de jogo de **Estagiário da Faria Lima 4**.
Cobre a geração procedural de salas, o jumpscare, as portas interativas, os scripts e como
configurar/testar tudo.

> Para instruções de **clonar e rodar o projeto**, veja o [README.md](README.md).

---

## 🎬 Cena principal

- **Cena de gameplay:** `Assets/MarpaStudio/DemoScene/DemoScene.unity` — é onde estão o
  escritório (`Props`), as portas e o player. **Rode/teste o jogo a partir dela.**
- `Assets/Scenes/SampleScene.unity` está praticamente vazia (só luz e câmera) e **não** é a
  cena de jogo.

---

## 🧩 Scripts e responsabilidades

Todos os scripts de gameplay ficam em `Assets/`. Comentários e labels em **português (pt-BR)**.

| Script | Função |
|---|---|
| `PlayerMovement.cs` | Movimento em 1ª pessoa com `CharacterController` (WASD), gravidade, pulo, agachar (Left Ctrl) e animação de andar. |
| `MouseLock.cs` (classe `MouseLook`) | Rotação da câmera em 1ª pessoa, trava o cursor e desenha a retícula. |
| `InteractiveDoor.cs` | Porta que abre/fecha ao mirar nela e apertar **E**. Calcula a dobradiça pelo mesh e troca o colisor por um `BoxCollider` que gira junto. |
| `JumpscareTrigger.cs` | Susto (imagem em tela cheia + grito) ao o player cruzar uma zona de trigger. |
| `OfficeReplicator.cs` | **Gerador procedural contínuo de salas** (o coração do sistema). |
| `RoomEntryTrigger.cs` | Trigger na emenda de cada sala; avisa o `OfficeReplicator` quando o player entra numa sala nova. |
| `Editor/OfficeReplicaEditor.cs` | Ferramenta de Editor (menu *Tools*) para gerar/limpar uma prévia estática da cadeia. |

---

## 🏢 Geração contínua de salas (`OfficeReplicator.cs`)

### Como funciona

O escritório `Props` é clonado para criar uma sequência **infinita e linear** de salas,
geradas **sob demanda** conforme o player avança.

1. No `Start()`, o manager corrige colisores, limpa réplicas "assadas" antigas
   (`Props_Replica_*`) e inicia a cadeia com a sala original como índice 0.
2. Mantém sempre `lookAhead` salas geradas **à frente** da sala atual do player.
3. Cada sala gerada recebe um `RoomEntryTrigger` na emenda. Quando o player o atravessa,
   `OnPlayerEnteredRoom()` gera a próxima sala e remove as antigas (`CullBehind`).

### Conexão "de ponta a ponta"

O escritório tem **uma única porta** (`Door`) — o `DoorWindow` é apenas o **vidro** dela
(objeto filho), **não** uma segunda porta. A abertura na **parede oposta** é o
**`WallDoorFlipped`** (parede com furo de porta, do lado contrário ao `Door`).

A cadeia conecta, portanto:

```
[Sala N]  Door (frente) ───────── WallDoorFlipped (fundo)  →  encaixa na  →  Door (frente) [Sala N+1]
```

- A **entrada** de cada sala nova é sua porta `Door` (vira interativa, na emenda).
- A **saída** de cada sala é seu `WallDoorFlipped` (abertura na parede oposta).
- O player atravessa o furo do `WallDoorFlipped` da sala atual, encontra a `Door` (fechada)
  da próxima sala na emenda, abre com **E** e segue — sempre em linha reta.

### Alinhamento por conector (robusto)

O encaixe usa **posições de mundo**, não um flip fixo de ângulo: calcula a direção
frente↔fundo de cada sala e gira a nova sala **somente no eixo Y** para as aberturas ficarem de
frente uma para a outra, depois encaixa a posição exatamente
(`entryDoor.position == exitConnector.position`). Isso:

- funciona com **qualquer escala** de sala;
- não depende de adivinhar as normais do mesh;
- garante que as salas **não se sobreponham** (cada uma se estende para o lado oposto da emenda).

### Tamanho aleatório

Cada sala recebe um fator de escala aleatório (`Random.Range(minScale, maxScale)`).
Por padrão escala **apenas X/Z** (footprint), mantendo Y=1 — assim o **piso fica nivelado** e a
**porta continua passável**. `scaleY = true` ativa escala uniforme total (pode desnivelar piso/porta).

### Limpeza de salas antigas (performance)

Salas muito atrás do player são destruídas (com teto e trigger, que são filhos).
A sala **original (índice 0) nunca é destruída** — ela é o template de clonagem.

### Parâmetros (Inspector do `OfficeReplicatorManager`)

| Campo | Padrão | Descrição |
|---|---|---|
| `minScale` / `maxScale` | `0.9` / `1.25` | Faixa do fator de escala aleatória por sala. |
| `scaleY` | `false` | `true` = escala uniforme (X,Y,Z). `false` = só X/Z (recomendado). |
| `lookAhead` | `1` | Quantas salas manter geradas à frente da atual. |
| `keepBehind` | `1` | Quantas salas manter atrás da atual antes de remover. |
| `replicaCount` | `3` | (Legado) usado apenas pela ferramenta de Editor. |

> O `OfficeReplicatorManager` é criado automaticamente em runtime
> (`[RuntimeInitializeOnLoadMethod]`). Para mudar os padrões, edite-os no script ou ajuste o
> componente em tempo de execução.

### Ferramenta de Editor (opcional)

- **Tools → Gerar Réplica do Escritório (Cena):** gera uma prévia estática da cadeia na cena.
- **Tools → Limpar Réplica do Escritório (Cena):** remove a prévia.

O **runtime ignora e limpa** réplicas assadas e gera tudo dinamicamente — então não é preciso
assar a cadeia para jogar.

---

## 👻 Jumpscare (`JumpscareTrigger.cs`)

Mostra uma **imagem em tela cheia + um grito** quando o player cruza uma zona de trigger.

### Configuração na cena

1. Crie um **GameObject vazio** (ex: `JumpscarePortaPrincipal`) na soleira da porta desejada.
   **Não** o torne filho da porta (ela gira ao abrir).
2. *Add Component → Box Collider*, marque **Is Trigger**, e ajuste o `Size` para cobrir o vão.
3. *Add Component → Jumpscare Trigger* (o `AudioSource` é adicionado automaticamente).
4. Arraste os assets nos campos do componente.

### Assets

- Imagem: `Assets/Jumpscare/ChatGPT Image 16 de jun. de 2026, 19_57_23.png` → campo **Scare Image**
  (importar como *Texture Type: Default*).
- Áudio: `Assets/Jumpscare/mago-clt-ce-elite.mp3` → campo **Scare Sound**.

### Parâmetros

| Campo | Padrão | Descrição |
|---|---|---|
| `scareImage` | — | Imagem do susto. Se vazio, usa um **fallback de tela vermelha**. |
| `scareSound` | — | Som do grito. Se vazio, só mostra a imagem. |
| `duration` | `1.2` | Segundos que a imagem fica na tela. |
| `onlyOnce` | `true` | Dispara uma única vez por partida. |

A detecção do player usa o mesmo critério das portas:
`GetComponentInParent<PlayerMovement>()` **ou** tag `Player`.

---

## 🚪 Portas interativas (`InteractiveDoor.cs`)

- Mire na porta (raycast do centro da tela) e aperte **E** para abrir/fechar.
- Mostra uma tooltip ("Aperte E para Abrir/Fechar a Porta") quando o player está olhando.
- `openAngle` padrão `-120°` (configurado pelo `OfficeReplicator` ao montar as salas).

---

## ✅ Como testar a geração de salas

1. Abra `Assets/MarpaStudio/DemoScene/DemoScene.unity` e dê **Play**.
2. Ande para frente e atravesse as portas em sequência.
3. **Esperado:** sala após sala, em linha reta; cada uma com porta para continuar; paredes sem
   sobreposição; salas com **tamanhos variados**; salas muito atrás são removidas.
4. **Console:** sem `NullReferenceException`; sem erro "Porta 'Door' não encontrada" ou
   "'WallDoorFlipped' não encontrado".

---

## ⚠️ Limitações conhecidas / ajustes

- **Premissa de geometria:** assume-se que `WallDoorFlipped` está na parede **oposta** ao
  `Door`. Se as salas saírem tortas/sobrepostas, o conector de saída precisa ser trocado
  (candidatos: `WallDoor`, `WallWindow`) ou a direção invertida.
- **Emenda com escalas diferentes:** salas vizinhas de tamanhos diferentes podem ter um leve
  descasamento cosmético no vão, e uma parede dupla na divisa (o `WallDoorFlipped` da sala
  atual + o `WallDoor` da próxima). Ambas têm furo alinhado → passável. Reduza a faixa de escala
  (ex: `0.95`–`1.15`) para emendas mais limpas.
- **Travar na passagem:** se o player travar, confira que os triggers estão como *Is Trigger* e
  que a faixa de escala não está extrema.
