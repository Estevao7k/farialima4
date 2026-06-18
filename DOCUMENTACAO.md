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

### Geometria real da sala

O escritório tem **uma única parede com porta** — a parede da **frente**:

| Parede | Objeto | Posição (mundo) |
|---|---|---|
| Frente (porta) | `WallDoor` + `Door` | `z ≈ -4.9` (centro `x=0`, porta em `x ≈ -3.2`) |
| Fundo (sólida) | `PlainWall` | `z ≈ +5.1` |
| Esquerda (janela) | `WallWindow` | `x ≈ -5.0` |
| Direita (sólida) | `PlainWall (1)` | `x ≈ +5.0` |

> ⚠️ `WallDoorFlipped` **não** é uma abertura na parede oposta — é apenas a variante
> espelhada da **mesma** parede da frente, co-localizada com `WallDoor`/`Door`. E `DoorWindow`
> é só o **vidro** da porta (filho de `Door`). Ou seja: **só existe uma porta, na frente.**

### Conexão das salas

Como só há uma porta, a cadeia conecta a **parede da porta** (`WallDoor`) da sala atual à
**parede traseira** (`PlainWall`) da sala seguinte — e **remove essa parede traseira** para
liberar a passagem:

```
... [Sala N+1]  (fundo removido) ║ WallDoor+Door [Sala N] ║ (fundo removido) [Sala N-1] ...
        corredor cresce em -z  ◄── porta ── porta ──►
```

- A **saída** de cada sala é sua porta da frente (`Door`, vira interativa).
- A **entrada** de cada sala (a parede `PlainWall` do fundo) é **removida**, ficando aberta.
- Na emenda fica a parede da porta da sala anterior: o player abre a `Door` com **E** e entra
  na sala seguinte (cujo fundo está aberto). Sempre em linha reta.

### Alinhamento por translação pura (robusto)

O encaixe usa **posições de mundo** e **somente translação** (sem rotação), então todas as
salas mantêm a mesma orientação e formam um corredor reto:

- **X/Z:** desloca a nova sala para que sua `PlainWall` traseira coincida com a `WallDoor` da
  sala atual; a nova sala se estende para o lado oposto (sem sobreposição).
- **Y:** nivela o piso da nova sala na altura do piso da sala original (`baseFloorY`), evitando
  degraus mesmo quando as salas têm escalas diferentes.

### Tamanho aleatório

Cada sala recebe um fator de escala **uniforme** aleatório (`Random.Range(minScale, maxScale)`,
aplicado em X, Y e Z igualmente). A escala **precisa ser uniforme** porque o pivô do `Props` é
rotacionado — escala não-uniforme (só X/Z) distorceria a sala (cisalhamento). O nivelamento de
piso (acima) compensa a mudança de altura, mantendo o chão sempre no mesmo nível.

### Limpeza de salas antigas (performance)

Salas muito atrás do player são destruídas (com teto e trigger, que são filhos).
A sala **original (índice 0) nunca é destruída** — ela é o template de clonagem.

### Parâmetros (Inspector do `OfficeReplicatorManager`)

| Campo | Padrão | Descrição |
|---|---|---|
| `minScale` / `maxScale` | `0.9` / `1.25` | Faixa do fator de escala **uniforme** aleatória por sala. |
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
4. **Console:** sem `NullReferenceException`; sem erro
   "Conectores 'WallDoor'/'PlainWall' não encontrados".

---

## ⚠️ Limitações conhecidas / ajustes

- **Emenda com escalas diferentes:** salas vizinhas de tamanhos diferentes têm larguras/alturas
  diferentes, então as paredes laterais e o teto podem ter um leve descasamento cosmético na
  divisa (um pequeno degrau na linha da parede ou no forro). O piso é sempre nivelado e a
  passagem é garantida. Reduza a faixa de escala (ex: `0.95`–`1.15`) para emendas mais limpas.
- **Escala uniforme obrigatória:** por causa do pivô rotacionado do `Props`, a escala é sempre
  uniforme (X=Y=Z). Escala não-uniforme distorceria a sala.
- **Travar na passagem:** se o player travar, confira que os triggers estão como *Is Trigger* e
  que a faixa de escala não está extrema.
