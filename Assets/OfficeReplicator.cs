using UnityEngine;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

public class OfficeReplicator : MonoBehaviour
{
    [Header("Configurações")]
    public GameObject officeParent;       // O objeto "Props" que contém o escritório original
    public GameObject connectingDoor;      // O objeto "Door" (Porta A) que serve como primeira conexão
    public GameObject secondDoor;          // O objeto "DoorWindow" (Porta B) para continuar a cadeia
    
    [Range(1, 10)]
    public int replicaCount = 3;           // (Legado) Quantidade usada apenas pelo gerador do Editor

    [Header("Geração Contínua")]
    public float minScale = 0.8f;          // Fator mínimo de escala aleatória das salas (footprint)
    public float maxScale = 1.5f;          // Fator máximo de escala aleatória das salas (footprint)
    public int lookAhead = 1;              // Salas mantidas geradas à frente da sala atual
    public int keepBehind = 1;             // Salas mantidas atrás da sala atual antes de remover

    [Header("Corredores entre salas")]
    public float minComprimentoCorredor = 4f;   // comprimento mínimo do corredor
    public float maxComprimentoCorredor = 9f;    // comprimento máximo do corredor
    public float espessuraCorredor = 0.2f;       // espessura de piso/teto/parede do corredor

    [Header("Variação de Salas")]
    [Range(0f, 0.6f)]
    public float chanceRemoverMovel = 0.3f;      // chance de ocultar cada cluster de móvel (varia layout)

    [Header("Debug")]
    public bool mostrarDebug = true;             // painel na tela com o estado da cadeia de salas

    // Dimensões base da sala original (largura X, altura Y) para dimensionar o corredor
    private float baseFloorY = 0f;
    private float baseLarguraSala = 10f;
    private float baseAlturaSala = 3f;

    // Bake de NavMesh em runtime (para a IA dos demônios)
    private NavMeshRuntime navRuntime;

    // Garante configuração única no primeiro carregamento (Start) e reconfiguração em reloads
    private bool jaConfigurou = false;

    private List<GameObject> activeReplicas = new List<GameObject>();

    // Estado da cadeia dinâmica (índice 0 = sala original "Props")
    private List<GameObject> chainRooms = new List<GameObject>();
    private List<GameObject> chainExitDoors = new List<GameObject>();
    private List<GameObject> chainCeilings = new List<GameObject>();
    private List<GameObject> chainCorridors = new List<GameObject>(); // corredor de ENTRADA de cada sala
    private List<RoomEntryTrigger> chainTriggers = new List<RoomEntryTrigger>();
    private int currentRoomIndex = 0;

    // Resultado da geração de uma única sala
    private class SpawnResult
    {
        public GameObject office;
        public GameObject exitDoor;    // parede da frente (WallDoor) do clone -> saída p/ próxima
        public GameObject ceiling;
        public GameObject corridor;    // corredor de ENTRADA desta sala (entre ela e a anterior)
        public Vector3 entryDoorPos;   // posição mundial da emenda (p/ posicionar o trigger)
        public Quaternion rotation;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void OnSceneLoad()
    {
        // Se já existe um OfficeReplicator na cena (colocado pelo dev para ajustar parâmetros no
        // Inspector), usa esse e não cria outro. Caso contrário, cria um gerenciador com os padrões.
        if (FindObjectOfType<OfficeReplicator>() != null) return;

        GameObject manager = new GameObject("OfficeReplicatorManager");
        manager.AddComponent<OfficeReplicator>();
        DontDestroyOnLoad(manager);
    }

    // Singleton: garante UM único gerenciador (evita gerar salas em dobro/sobrepostas)
    private static OfficeReplicator instancia;

    void Awake()
    {
        if (instancia != null && instancia != this)
        {
            Destroy(gameObject);
            return;
        }
        instancia = this;
    }

    void OnEnable()
    {
        // Reconfigura a cadeia ao recarregar a fase (ex.: após a morte). O Start cobre o 1º load.
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
    }

    void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        // Só reconfigura em reloads (o 1º carregamento é tratado pelo Start)
        if (jaConfigurou) ConfigurarCena();
    }

    void Start()
    {
        ConfigurarCena();
    }

    void ConfigurarCena()
    {
        // Referências da cena podem estar destruídas após um reload — sempre re-encontra
        officeParent = GameObject.Find("Props");
        connectingDoor = GameObject.Find("Door");
        secondDoor = GameObject.Find("DoorWindow");

        if (officeParent == null || connectingDoor == null)
        {
            // Cena sem o escritório (ex.: SampleScene) — não há o que gerar
            return;
        }

        jaConfigurou = true;

        // Sanitiza parâmetros: se uma instância serializada antiga deste componente trouxe campos
        // zerados (campos adicionados depois da última serialização viram 0), força valores válidos.
        SanitizarParametros();

        // 1. Corrige colisores nas paredes, lâmpadas e tetos
        FixWallColliders();
        FixLampColliders();
        FixCeilingColliders();

        // 2. Remove as luzes antigas
        RemoveOldLights();

        // Restaura as janelas ausentes no escritório principal
        RestoreMissingWindows(officeParent);

        // Limpa scripts InteractiveDoor duplicados/aninhados em partes de portas (como o vidro)
        CleanDuplicateInteractiveDoors(officeParent);

        // Configura a porta A original
        SetupInteractiveDoor(connectingDoor);

        // Gera visões de arranha-céu no escritório principal
        CreateSkyscraperViews(officeParent);

        // Remove os tiles de piso EXTRAS (Floor (1), Floor (2)...) que se estendem para fora das
        // paredes e duplicariam/conflitariam com o piso do corredor e das salas vizinhas.
        // Feito ANTES de clonar -> todas as réplicas já nascem sem esses tiles.
        RemoverPisosExtras(officeParent);

        // Configura a porta B original se existir
        if (secondDoor != null)
        {
            SetupInteractiveDoor(secondDoor);
        }

        // Garante o componente de bake de NavMesh em runtime
        if (navRuntime == null) navRuntime = GetComponent<NavMeshRuntime>();
        if (navRuntime == null) navRuntime = gameObject.AddComponent<NavMeshRuntime>();

        // Remove qualquer cadeia "assada" na cena (via Editor) para gerar dinamicamente do zero
        ClearActiveReplicas();

        // Inicia a cadeia dinâmica: sala original como índice 0, e gera as primeiras salas à frente
        InitializeChain();
    }

    // Garante valores válidos mesmo se uma instância serializada antiga trouxe campos zerados.
    void SanitizarParametros()
    {
        if (maxScale < 0.1f) maxScale = 1.5f;
        if (minScale < 0.1f) minScale = 0.8f;
        if (minScale > maxScale) { float t = minScale; minScale = maxScale; maxScale = t; }

        if (maxComprimentoCorredor < 0.5f) maxComprimentoCorredor = 9f;
        if (minComprimentoCorredor < 0.5f) minComprimentoCorredor = 4f;
        if (minComprimentoCorredor > maxComprimentoCorredor) minComprimentoCorredor = maxComprimentoCorredor;

        if (espessuraCorredor < 0.01f) espessuraCorredor = 0.2f;
        if (lookAhead < 1) lookAhead = 1;
        if (keepBehind < 0) keepBehind = 1;
        if (chanceRemoverMovel < 0f) chanceRemoverMovel = 0.3f;
    }

    // Desativa os tiles de piso extras ("Floor (1)", "Floor (2)"...) que ficam FORA das paredes.
    // O tile principal "Floor" cobre o interior da sala; os extras só causavam piso duplicado
    // (z-fighting) com o corredor e as salas vizinhas.
    void RemoverPisosExtras(GameObject sala)
    {
        if (sala == null) return;
        foreach (Transform t in sala.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Floor ("))   // "Floor (1)", "Floor (2)", ... (mantém "Floor")
                t.gameObject.SetActive(false);
        }
    }

    // Painel de debug: mostra a posição (Z) de cada sala/corredor ativo para checar a marcha linear.
    void OnGUI()
    {
        if (!mostrarDebug) return;

        GUIStyle estilo = new GUIStyle(GUI.skin.box);
        estilo.alignment = TextAnchor.UpperLeft;
        estilo.fontSize = 14;
        estilo.normal.textColor = Color.green;

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine($"Salas: {chainRooms.Count} | atual: {currentRoomIndex} | look:{lookAhead} keep:{keepBehind}");
        sb.AppendLine($"corredor=[{minComprimentoCorredor:F0},{maxComprimentoCorredor:F0}] escala=[{minScale:F2},{maxScale:F2}]");
        for (int i = 0; i < chainRooms.Count; i++)
        {
            GameObject r = chainRooms[i];
            string z = r != null ? r.transform.position.z.ToString("F1") : "DESTRUIDA";
            string esc = r != null ? r.transform.lossyScale.x.ToString("F2") : "-";
            bool temCorr = i < chainCorridors.Count && chainCorridors[i] != null;
            sb.AppendLine($"[{i}] z={z} escala={esc} corredorEntrada={(temCorr ? "SIM" : "nao")}");
        }

        GUI.Label(new Rect(10, 10, 430, 30 + 20 * (chainRooms.Count + 2)), sb.ToString(), estilo);
    }

    void InitializeChain()
    {
        chainRooms.Clear();
        chainExitDoors.Clear();
        chainCeilings.Clear();
        chainCorridors.Clear();
        chainTriggers.Clear();
        currentRoomIndex = 0;

        // Altura do piso da sala original — todas as salas serão niveladas nesta altura
        Transform room0Floor = FindChildRecursive(officeParent.transform, "Floor");
        baseFloorY = room0Floor != null ? room0Floor.position.y : 0f;

        // Mede a largura/altura base da sala (para dimensionar o corredor proporcionalmente)
        MedirDimensoesBase();

        // A sala só tem UMA parede com porta (a da frente). O encadeamento conecta a parede da
        // porta (WallDoor) da sala atual à parede traseira (PlainWall) da próxima — esta última é
        // removida para liberar a passagem. Por isso o conector de saída é a parede da frente.
        Transform room0Exit = FindChildRecursive(officeParent.transform, "WallDoor");
        if (room0Exit == null)
        {
            Debug.LogError("[OfficeReplicator] 'WallDoor' não encontrado no Props original — cadeia não pode ser gerada.");
        }

        chainRooms.Add(officeParent);
        chainExitDoors.Add(room0Exit != null ? room0Exit.gameObject : null);
        chainCeilings.Add(null);
        chainCorridors.Add(null);
        chainTriggers.Add(null);

        EnsureRoomsAhead();
    }

    // Mede largura (X) e altura (Y) aproximadas da sala original a partir das paredes,
    // para dimensionar os corredores de forma proporcional.
    void MedirDimensoesBase()
    {
        Transform esq = FindChildRecursive(officeParent.transform, "WallWindow");   // parede esquerda
        Transform dir = FindChildRecursive(officeParent.transform, "PlainWall (1)"); // parede direita
        if (esq != null && dir != null)
            baseLarguraSala = Mathf.Abs(dir.position.x - esq.position.x);
        baseLarguraSala = Mathf.Clamp(baseLarguraSala, 6f, 14f);
        baseAlturaSala = 3f; // altura típica do escritório
    }

    void SetupInteractiveDoor(GameObject door)
    {
        InteractiveDoor interactive = door.GetComponent<InteractiveDoor>();
        if (interactive == null)
        {
            interactive = door.AddComponent<InteractiveDoor>();
            interactive.hingeSide = InteractiveDoor.HingeSide.Left;
            interactive.interactionDistance = 3.5f;
            interactive.speed = 4f;
        }
        interactive.openAngle = -120f; // Abre mais, liberando mais espaço de passagem
    }

    // Gera UMA sala após 'currentOffice', conectando a parede traseira (PlainWall) da nova sala
    // na parede da porta (WallDoor / 'exitConnector') da sala atual, por translação pura.
    // Aplica escala uniforme aleatória e nivela o piso. Retorna null se faltarem conectores.
    SpawnResult SpawnRoomAfter(GameObject currentOffice, GameObject exitConnector, int newIndex)
    {
        GameObject ceiling = FindCeiling();

        // 1. Instancia o próximo escritório na cadeia
        GameObject nextOffice = Instantiate(officeParent);
        nextOffice.name = $"Props_Replica_{newIndex}";

        // Escala UNIFORME aleatória: o pivô do Props é rotacionado, então escala não-uniforme
        // (só X/Z) distorceria a sala (cisalhamento). Uniforme preserva os ângulos retos.
        float f = Random.Range(minScale, maxScale);
        nextOffice.transform.localScale = officeParent.transform.localScale * f;

        // Gera visões de arranha-céu na réplica
        CreateSkyscraperViews(nextOffice);

        // Duplica o teto e coloca como filho do novo escritório
        GameObject nextCeiling = null;
        if (ceiling != null)
        {
            nextCeiling = Instantiate(ceiling);
        }
        else
        {
            GameObject ceilingPrefab = null;
#if UNITY_EDITOR
            ceilingPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MarpaStudio/Built-In/Prefabs/Ceiling.prefab");
#endif
            if (ceilingPrefab != null)
            {
                nextCeiling = Instantiate(ceilingPrefab);
            }
        }

        if (nextCeiling != null)
        {
            nextCeiling.name = $"Ceiling_Replica_{newIndex}";
            nextCeiling.transform.parent = nextOffice.transform;

            // Calcula a posição e rotação local do teto em relação ao Props pai
            Vector3 ceilingLocalPos;
            Quaternion ceilingLocalRot;

            if (ceiling != null && IsInScene(ceiling))
            {
                ceilingLocalPos = officeParent.transform.InverseTransformPoint(ceiling.transform.position);
                ceilingLocalRot = Quaternion.Inverse(officeParent.transform.rotation) * ceiling.transform.rotation;
            }
            else
            {
                ceilingLocalPos = officeParent.transform.InverseTransformPoint(officeParent.transform.position + Vector3.up * -0.021f);
                ceilingLocalRot = Quaternion.Inverse(officeParent.transform.rotation);
            }

            // Aplica a mesma transformação relativa no clone
            nextCeiling.transform.localPosition = ceilingLocalPos;
            nextCeiling.transform.localRotation = ceilingLocalRot;
        }

        // 2. Encontra os conectores no clone:
        //    - "WallDoor": parede da frente (tem a porta) -> saída desta sala para a PRÓXIMA.
        //    - "PlainWall": parede traseira sólida -> entrada (vinda da sala atual); será REMOVIDA.
        //    - "Door": a porta da frente, que vira interativa (saída para a próxima sala).
        //    - "Floor": piso, usado para nivelar a sala.
        Transform frontWallT = FindChildRecursive(nextOffice.transform, "WallDoor");
        Transform backWallT = FindChildRecursive(nextOffice.transform, "PlainWall");
        Transform doorT = FindChildRecursive(nextOffice.transform, "Door");
        Transform floorT = FindChildRecursive(nextOffice.transform, "Floor");

        if (frontWallT == null || backWallT == null)
        {
            Debug.LogError($"[OfficeReplicator] Conectores 'WallDoor'/'PlainWall' não encontrados no clone {newIndex}!");
            if (nextCeiling != null) Destroy(nextCeiling);
            Destroy(nextOffice);
            return null;
        }

        // 3. Constrói o CORREDOR entre a sala atual e a nova. Ele parte da parede da porta
        //    (exitConnector) da sala atual e cresce na direção de saída (centro -> porta).
        Vector3 inicioCorredor = exitConnector.transform.position;
        Vector3 dirCrescimento = inicioCorredor - currentOffice.transform.position;
        dirCrescimento.y = 0f;
        if (dirCrescimento.sqrMagnitude < 0.0001f) dirCrescimento = Vector3.back;
        dirCrescimento.Normalize();

        float comprimento = Random.Range(minComprimentoCorredor, maxComprimentoCorredor);
        // Largura/altura proporcionais à sala ATUAL (de onde se sai), para a emenda ficar limpa
        float escalaAtual = currentOffice.transform.lossyScale.x;
        float larguraCorredor = baseLarguraSala * escalaAtual;
        float alturaCorredor = baseAlturaSala * escalaAtual;

        GameObject corredor = ConstruirCorredor(inicioCorredor, dirCrescimento, comprimento,
            larguraCorredor, alturaCorredor, currentOffice);

        // Fim do corredor (mundo, no nível do piso) onde a nova sala se encaixa
        Vector3 fimCorredor = new Vector3(inicioCorredor.x, baseFloorY, inicioCorredor.z)
                              + dirCrescimento * comprimento;

        // 4. Alinhamento por TRANSLAÇÃO PURA (sem rotação -> corredor reto). Encaixa a parede
        //    traseira (PlainWall) da nova sala no FIM do corredor; nivela o piso em baseFloorY.
        Vector3 delta;
        delta.x = fimCorredor.x - backWallT.position.x;
        delta.z = fimCorredor.z - backWallT.position.z;
        delta.y = baseFloorY - (floorT != null ? floorT.position.y : nextOffice.transform.position.y);
        nextOffice.transform.position += delta;

        // Posição da emenda (fim do corredor) para posicionar o trigger de entrada
        Vector3 entryDoorPos = fimCorredor;

        // 5. Remove a parede traseira (PlainWall) da nova sala para liberar a passagem do corredor.
        Destroy(backWallT.gameObject);

        // 6. A porta da frente da nova sala vira interativa (é a saída para a próxima sala)
        if (doorT != null) SetupInteractiveDoor(doorT.gameObject);

        // 7. Varia o layout de móveis para a sala não parecer idêntica às outras
        AplicarVariacaoDeSala(nextOffice);

        // Próxima saída = parede da frente (WallDoor) desta nova sala
        GameObject newExitDoor = frontWallT.gameObject;

        // Garante colisores nas novas lâmpadas e tetos
        FixLampColliders();
        FixCeilingColliders();

        return new SpawnResult
        {
            office = nextOffice,
            exitDoor = newExitDoor,
            ceiling = nextCeiling,
            corridor = corredor,
            entryDoorPos = entryDoorPos,
            rotation = nextOffice.transform.rotation
        };
    }

    // Constrói um corredor reto (piso, teto e duas paredes laterais) reaproveitando os MATERIAIS
    // do escritório, em geometria primitiva (caixas) com dimensões exatas — garante alinhamento e
    // passagem sem gaps. Não é filho de sala escalada (evita herdar escala); é destruído no cull.
    GameObject ConstruirCorredor(Vector3 inicio, Vector3 dir, float comprimento,
        float largura, float altura, GameObject salaRef)
    {
        GameObject corr = new GameObject("Corredor");
        corr.transform.position = new Vector3(inicio.x, baseFloorY, inicio.z);
        corr.transform.rotation = Quaternion.LookRotation(dir, Vector3.up); // +Z local = direção

        Material matPiso = PegarMaterialDe(salaRef, "Floor");
        Material matParede = PegarMaterialDe(salaRef, "PlainWall (1)");
        if (matParede == null) matParede = PegarMaterialDe(salaRef, "WallDoor");
        Material matTeto = null;
        GameObject teto = FindCeiling();
        if (teto != null) { Renderer r = teto.GetComponentInChildren<Renderer>(); if (r != null) matTeto = r.sharedMaterial; }
        if (matTeto == null) matTeto = matParede;

        float e = espessuraCorredor;
        float meio = comprimento * 0.5f;

        CriarCaixaCorredor(corr.transform, "Piso", new Vector3(0, -e * 0.5f, meio),
            new Vector3(largura, e, comprimento), matPiso);
        CriarCaixaCorredor(corr.transform, "Teto", new Vector3(0, altura + e * 0.5f, meio),
            new Vector3(largura, e, comprimento), matTeto);
        CriarCaixaCorredor(corr.transform, "ParedeEsq", new Vector3(-largura * 0.5f, altura * 0.5f, meio),
            new Vector3(e, altura, comprimento), matParede);
        CriarCaixaCorredor(corr.transform, "ParedeDir", new Vector3(largura * 0.5f, altura * 0.5f, meio),
            new Vector3(e, altura, comprimento), matParede);

        return corr;
    }

    void CriarCaixaCorredor(Transform pai, string nome, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject caixa = GameObject.CreatePrimitive(PrimitiveType.Cube); // já vem com BoxCollider
        caixa.name = nome;
        caixa.transform.SetParent(pai, false);
        caixa.transform.localPosition = localPos;
        caixa.transform.localScale = localScale;
        Renderer rend = caixa.GetComponent<Renderer>();
        if (rend != null && mat != null) rend.sharedMaterial = mat;
    }

    Material PegarMaterialDe(GameObject sala, string nomeFilho)
    {
        if (sala == null) return null;
        Transform t = FindChildRecursive(sala.transform, nomeFilho);
        if (t == null) return null;
        Renderer r = t.GetComponentInChildren<Renderer>();
        return r != null ? r.sharedMaterial : null;
    }

    // Oculta aleatoriamente clusters de móveis para variar o layout entre salas (sem assets novos).
    void AplicarVariacaoDeSala(GameObject sala)
    {
        if (chanceRemoverMovel <= 0f) return;
        string[] alvos = { "DeskBase", "OfficeChair", "Archive", "Closet", "TrashCan", "Board" };
        foreach (Transform t in sala.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            bool ehMovel = false;
            foreach (string a in alvos) { if (n.StartsWith(a)) { ehMovel = true; break; } }
            if (ehMovel && Random.value < chanceRemoverMovel)
                t.gameObject.SetActive(false);
        }
    }

    // Garante que existam 'lookAhead' salas geradas à frente da sala atual do jogador
    void EnsureRoomsAhead()
    {
        List<int> novas = new List<int>();

        while (chainRooms.Count - 1 < currentRoomIndex + lookAhead)
        {
            int lastIdx = chainRooms.Count - 1;
            GameObject curr = chainRooms[lastIdx];
            GameObject exitDoor = chainExitDoors[lastIdx];

            // Sem sala/porta válida na ponta da cadeia: não dá pra continuar
            if (curr == null || exitDoor == null) break;

            int newIndex = chainRooms.Count;
            SpawnResult r = SpawnRoomAfter(curr, exitDoor, newIndex);
            if (r == null) break;

            chainRooms.Add(r.office);
            chainExitDoors.Add(r.exitDoor); // pode ser null (sala sem Porta B encerra a cadeia)
            chainCeilings.Add(r.ceiling);
            chainCorridors.Add(r.corridor);
            chainTriggers.Add(AddRoomTrigger(newIndex, r.entryDoorPos, r.rotation, r.office));
            novas.Add(newIndex);
        }

        if (novas.Count > 0)
        {
            // Refaz o NavMesh ANTES de spawnar os demônios (para o SamplePosition funcionar)
            RebakeNavMesh();
            foreach (int idx in novas)
            {
                if (GerenciadorDemonios.Instance != null && chainRooms[idx] != null)
                {
                    Vector3 centro = new Vector3(chainRooms[idx].transform.position.x,
                                                 baseFloorY + 1f,
                                                 chainRooms[idx].transform.position.z);
                    GerenciadorDemonios.Instance.AoGerarSala(chainRooms[idx], idx, centro);
                }
            }
        }
    }

    // Chamado pelo RoomEntryTrigger quando o jogador entra na sala 'index'
    public void OnPlayerEnteredRoom(int index)
    {
        currentRoomIndex = Mathf.Max(currentRoomIndex, index);
        EnsureRoomsAhead();
        CullBehind();
    }

    // Remove salas (com teto/trigger filhos) e o corredor de entrada muito atrás do jogador
    void CullBehind()
    {
        int cullMax = currentRoomIndex - keepBehind - 1;
        bool removeu = false;
        // Começa em 1: a sala original (índice 0) é o template de clonagem e nunca é destruída
        for (int i = 1; i <= cullMax && i < chainRooms.Count; i++)
        {
            if (chainRooms[i] != null)
            {
                Destroy(chainRooms[i]); // teto e trigger são filhos -> destruídos junto
                if (chainCorridors[i] != null) Destroy(chainCorridors[i]); // corredor é objeto raiz
                chainRooms[i] = null;
                chainExitDoors[i] = null;
                chainCeilings[i] = null;
                chainCorridors[i] = null;
                chainTriggers[i] = null;
                removeu = true;
            }
        }
        if (removeu) RebakeNavMesh();
    }

    // Recalcula o NavMesh cobrindo as salas/corredores ativos
    void RebakeNavMesh()
    {
        if (navRuntime == null) return;
        Bounds? limites = CalcularLimitesAtivos();
        if (limites.HasValue) navRuntime.Rebake(limites.Value);
    }

    // Limites (mundo) que englobam os renderers de todas as salas e corredores ativos
    Bounds? CalcularLimitesAtivos()
    {
        bool achou = false;
        Bounds b = new Bounds();
        for (int i = 0; i < chainRooms.Count; i++)
        {
            EngolirRenderers(chainRooms[i], ref b, ref achou);
            if (i < chainCorridors.Count) EngolirRenderers(chainCorridors[i], ref b, ref achou);
        }
        return achou ? b : (Bounds?)null;
    }

    void EngolirRenderers(GameObject go, ref Bounds b, ref bool achou)
    {
        if (go == null) return;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (!achou) { b = r.bounds; achou = true; }
            else b.Encapsulate(r.bounds);
        }
    }

    // Cria o trigger de entrada na emenda da sala 'index' (filho da sala -> some no cull)
    RoomEntryTrigger AddRoomTrigger(int index, Vector3 worldPos, Quaternion rot, GameObject parentRoom)
    {
        GameObject trig = new GameObject($"RoomTrigger_{index}");
        trig.transform.position = worldPos;
        // Alinhado ao mundo (o corredor é alinhado aos eixos); ignora o tilt do pivô do Props
        trig.transform.rotation = Quaternion.identity;
        trig.transform.SetParent(parentRoom.transform, true); // mantém posição mundial

        BoxCollider box = trig.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(10f, 3f, 2f); // cobre toda a largura do vão da porta na emenda
        box.center = new Vector3(0f, 1.5f, 0f); // eleva para cobrir a altura do jogador

        RoomEntryTrigger ret = trig.AddComponent<RoomEntryTrigger>();
        ret.manager = this;
        ret.roomIndex = index;
        return ret;
    }

    void ClearActiveReplicas()
    {
        GameObject oldReplica = GameObject.Find("Props_Replica");
        if (oldReplica != null) Destroy(oldReplica);

        foreach (GameObject replica in activeReplicas)
        {
            if (replica != null) Destroy(replica);
        }
        activeReplicas.Clear();

        // Destrói réplicas e tetos "assados" na cena (via Editor) que ficam por nome
        GameObject[] allObjects = GameObject.FindObjectsOfType<GameObject>();
        foreach (GameObject go in allObjects)
        {
            if (go.name.StartsWith("Ceiling_Replica_") || go.name.StartsWith("Props_Replica_"))
            {
                Destroy(go);
            }
        }
    }

    GameObject FindClosestWallTo(GameObject target)
    {
        GameObject[] allObjects = GameObject.FindObjectsOfType<GameObject>();
        GameObject closestWall = null;
        float minDist = float.MaxValue;

        foreach (GameObject go in allObjects)
        {
            if (go.name.Contains("WallDoor") || go.name.Contains("WallDoorFlipped") || go.name.Contains("DoorWindow"))
            {
                if (go.transform.root.name.Contains("Replica"))
                    continue;

                float dist = Vector3.Distance(go.transform.position, target.transform.position);
                if (dist < minDist)
                {
                    minDist = dist;
                    closestWall = go;
                }
            }
        }

        return closestWall != null ? closestWall : target;
    }

    GameObject FindClosestWallToInHierarchy(GameObject target, Transform root)
    {
        Transform[] allChildren = root.GetComponentsInChildren<Transform>(true);
        GameObject closestWall = null;
        float minDist = float.MaxValue;

        foreach (Transform t in allChildren)
        {
            GameObject go = t.gameObject;
            if (go.name.Contains("WallDoor") || go.name.Contains("WallDoorFlipped") || go.name.Contains("DoorWindow"))
            {
                float dist = Vector3.Distance(go.transform.position, target.transform.position);
                if (dist < minDist)
                {
                    minDist = dist;
                    closestWall = go;
                }
            }
        }

        return closestWall != null ? closestWall : target;
    }

    public static void FixWallColliders()
    {
        GameObject[] allObjects = Resources.FindObjectsOfTypeAll<GameObject>();
        foreach (GameObject go in allObjects)
        {
            if (go.hideFlags == HideFlags.NotEditable || go.hideFlags == HideFlags.HideAndDontSave)
                continue;
#if UNITY_EDITOR
            if (UnityEditor.EditorUtility.IsPersistent(go))
                continue;
#endif

            if (go.name.Contains("WallDoor") || go.name.Contains("WallDoorFlipped") || go.name.Contains("WallWindow"))
            {
                BoxCollider boxCol = go.GetComponent<BoxCollider>();
                if (boxCol != null)
                {
                    if (Application.isPlaying)
                        Destroy(boxCol);
                    else
                        DestroyImmediate(boxCol);
                }

                MeshCollider meshCol = go.GetComponent<MeshCollider>();
                if (meshCol == null)
                {
                    go.AddComponent<MeshCollider>();
                }
            }
        }
    }

    public static void FixLampColliders()
    {
        GameObject[] allObjects = Resources.FindObjectsOfTypeAll<GameObject>();
        foreach (GameObject go in allObjects)
        {
            if (go.hideFlags == HideFlags.NotEditable || go.hideFlags == HideFlags.HideAndDontSave)
                continue;
#if UNITY_EDITOR
            if (UnityEditor.EditorUtility.IsPersistent(go))
                continue;
#endif

            // Identifica lâmpadas e adiciona BoxCollider
            if (go.name.IndexOf("Lamp01", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                BoxCollider boxCol = go.GetComponent<BoxCollider>();
                if (boxCol == null)
                {
                    boxCol = go.AddComponent<BoxCollider>();
                    MeshFilter filter = go.GetComponent<MeshFilter>();
                    if (filter != null && filter.sharedMesh != null)
                    {
                        boxCol.center = filter.sharedMesh.bounds.center;
                        boxCol.size = filter.sharedMesh.bounds.size;
                    }
                    else
                    {
                        boxCol.size = new Vector3(1.2f, 0.2f, 0.2f);
                        boxCol.center = Vector3.zero;
                    }
                }
                else
                {
                    boxCol.enabled = true;
                }
            }
        }
    }

    public static void FixCeilingColliders()
    {
        GameObject[] allObjects = Resources.FindObjectsOfTypeAll<GameObject>();
        foreach (GameObject go in allObjects)
        {
            if (go.hideFlags == HideFlags.NotEditable || go.hideFlags == HideFlags.HideAndDontSave)
                continue;
#if UNITY_EDITOR
            if (UnityEditor.EditorUtility.IsPersistent(go))
                continue;
#endif

            // Identifica tetos e adiciona BoxCollider
            if (go.name.IndexOf("Ceiling", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                BoxCollider boxCol = go.GetComponent<BoxCollider>();
                if (boxCol == null)
                {
                    boxCol = go.AddComponent<BoxCollider>();
                    MeshFilter filter = go.GetComponent<MeshFilter>();
                    if (filter != null && filter.sharedMesh != null)
                    {
                        boxCol.center = filter.sharedMesh.bounds.center;
                        boxCol.size = filter.sharedMesh.bounds.size;
                    }
                    else
                    {
                        boxCol.size = new Vector3(15f, 0.2f, 15f);
                        boxCol.center = Vector3.zero;
                    }
                }
                else
                {
                    boxCol.enabled = true;
                }
            }
        }
    }

    public static GameObject FindCeiling()
    {
        // 1. Tenta encontrar o objeto ativo chamado "Ceiling"
        GameObject ceiling = GameObject.Find("Ceiling");
        if (ceiling != null) return ceiling;

        // 2. Se não encontrar, busca em todos os GameObjects (incluindo inativos)
        GameObject[] allObjects = Resources.FindObjectsOfTypeAll<GameObject>();
        foreach (GameObject go in allObjects)
        {
#if UNITY_EDITOR
            if (UnityEditor.EditorUtility.IsPersistent(go))
                continue;
#endif
            if (go.name.Equals("Ceiling", System.StringComparison.OrdinalIgnoreCase) && !go.name.Contains("Replica"))
            {
                return go;
            }
        }

        // 3. Busca qualquer objeto que contenha "Ceiling" no nome
        foreach (GameObject go in allObjects)
        {
#if UNITY_EDITOR
            if (UnityEditor.EditorUtility.IsPersistent(go))
                continue;
#endif
            if (go.name.IndexOf("Ceiling", System.StringComparison.OrdinalIgnoreCase) >= 0 && !go.name.Contains("Replica"))
            {
                return go;
            }
        }

        return null;
    }

    public static bool IsInScene(GameObject go)
    {
        return go != null && go.scene.name != null;
    }

    public static void RemoveOverlappingObjects(GameObject originalOffice, GameObject replicaOffice)
    {
        Transform[] replicaTransforms = replicaOffice.GetComponentsInChildren<Transform>(true);
        Transform[] originalTransforms = originalOffice.GetComponentsInChildren<Transform>(true);

        System.Collections.Generic.List<GameObject> toDestroy = new System.Collections.Generic.List<GameObject>();

        foreach (Transform rT in replicaTransforms)
        {
            if (rT == null || rT == replicaOffice.transform) continue;

            if (rT.GetComponent<Renderer>() == null && rT.GetComponent<Collider>() == null)
                continue;

            foreach (Transform oT in originalTransforms)
            {
                if (oT == null || oT == originalOffice.transform) continue;
                if (oT.name != rT.name) continue;

                float dist = Vector3.Distance(rT.position, oT.position);
                if (dist < 0.05f) 
                {
                    toDestroy.Add(rT.gameObject);
                    break;
                }
            }
        }

        int count = toDestroy.Count;
        for (int i = 0; i < count; i++)
        {
            if (toDestroy[i] != null)
            {
                if (Application.isPlaying)
                    Destroy(toDestroy[i]);
                else
                {
#if UNITY_EDITOR
                    UnityEditor.Undo.DestroyObjectImmediate(toDestroy[i]);
#endif
                }
            }
        }
    }

    Transform FindChildRecursive(Transform parent, string name)
    {
        if (parent.name == name) return parent;

        foreach (Transform child in parent)
        {
            Transform found = FindChildRecursive(child, name);
            if (found != null) return found;
        }
        return null;
    }

    private static Material skyscraperMaterial = null;

    public static Material GetSkyscraperMaterial()
    {
        if (skyscraperMaterial != null) return skyscraperMaterial;

        // Tenta carregar a textura
        Texture2D tex = null;
#if UNITY_EDITOR
        tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/MarpaStudio/Textures/skyscraper_skyline_view.jpg");
#endif
        if (tex == null)
        {
            // Tenta encontrar em tempo de execução se já estiver importado
            tex = Resources.Load<Texture2D>("skyscraper_skyline_view");
        }

        // Se não encontrar, tenta buscar em tempo de execução de forma geral na pasta de texturas
        if (tex == null)
        {
            Texture2D[] allTextures = Resources.FindObjectsOfTypeAll<Texture2D>();
            foreach (Texture2D t in allTextures)
            {
                if (t.name == "skyscraper_skyline_view")
                {
                    tex = t;
                    break;
                }
            }
        }

        // Cria o material usando Shader Unlit/Texture ou Fallback
        Shader shader = Shader.Find("Unlit/Texture");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Self-Illuminin/Diffuse");
        if (shader == null) shader = Shader.Find("Standard");

        skyscraperMaterial = new Material(shader);
        skyscraperMaterial.name = "SkyscraperViewMaterial";

        if (tex != null)
        {
            skyscraperMaterial.mainTexture = tex;
        }

        return skyscraperMaterial;
    }

    public static void CreateSkyscraperViews(GameObject office)
    {
        // Encontra todas as janelas na hierarquia do escritório
        List<Transform> windows = new List<Transform>();
        FindWindowsRecursive(office.transform, windows);

        foreach (Transform w in windows)
        {
            // Evita criar duplicados
            Transform existingBillboard = w.Find("Skyscraper_Billboard");
            if (existingBillboard != null)
                continue;

            // Cria um Quad primitivo para exibir a imagem da cidade
            GameObject billboard = GameObject.CreatePrimitive(PrimitiveType.Quad);
            billboard.name = "Skyscraper_Billboard";
            billboard.transform.parent = w;

            // Remove o MeshCollider do Quad para não colidir com o jogador ou câmeras
            Collider col = billboard.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying)
                    Destroy(col);
                else
                    DestroyImmediate(col);
            }

            // Calcula a direção para fora do escritório
            Vector3 directionFromCenter = (w.position - office.transform.position);
            directionFromCenter.y = 0; // Mantém horizontal
            directionFromCenter.Normalize();

            // Posiciona o billboard ligeiramente atrás da janela para não invadir o espaço do escritório
            billboard.transform.position = w.position + directionFromCenter * 0.5f;

            // Rotaciona o billboard para encarar a janela (o lado visível do Quad aponta para trás do seu forward)
            billboard.transform.rotation = Quaternion.LookRotation(directionFromCenter, Vector3.up);

            // Redimensiona o billboard com um tamanho menor para não ultrapassar as paredes do escritório, mas cobrindo o vão de 10m x 3m
            billboard.transform.localScale = new Vector3(8.725f, 3.5f, 1f);

            // Aplica o material do arranha-céu e desativa sombras/recebimento de luzes para não interferir na iluminação
            Material skyMaterial = GetSkyscraperMaterial();
            Renderer rend = billboard.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
                if (skyMaterial != null)
                {
                    rend.sharedMaterial = skyMaterial;
                }
            }

            // Cria a luz SpotLight vinda da janela
            Transform existingLight = w.Find("Skyscraper_WindowLight");
            if (existingLight == null)
            {
                GameObject lightGo = new GameObject("Skyscraper_WindowLight");
                lightGo.transform.parent = w;

#if UNITY_EDITOR
                if (!Application.isPlaying)
                {
                    UnityEditor.Undo.RegisterCreatedObjectUndo(lightGo, "Gerar Luz da Janela");
                }
#endif

                Light spotLight = lightGo.AddComponent<Light>();
                spotLight.type = LightType.Spot;
                spotLight.color = new Color(1.0f, 0.96f, 0.85f); // Luz solar direta quente e intensa
                spotLight.intensity = 6.0f; // Intensidade solar forte para criar feixes claros
                spotLight.range = 30f;
                spotLight.spotAngle = 100f; // Ângulo bem aberto para espalhar a luz solar pelo escritório
                spotLight.shadows = LightShadows.Soft;

                // Posiciona a luz próxima à janela e ligeiramente acima
                lightGo.transform.position = w.position + directionFromCenter * 1.0f + Vector3.up * 1.0f;

                // Rotaciona a luz para apontar para dentro, com uma inclinação realista do sol
                Vector3 targetDirection = -directionFromCenter;
                targetDirection.y = -0.35f; // Inclinação do sol
                targetDirection.Normalize();
                lightGo.transform.rotation = Quaternion.LookRotation(targetDirection, Vector3.up);
            }
        }

        // Cria a luz de preenchimento (fill light) no centro do escritório para simular a luz rebatida do sol (indirect bounce light)
        Transform existingFillLight = office.transform.Find("Skyscraper_FillLight");
        if (existingFillLight == null)
        {
            GameObject fillLightGo = new GameObject("Skyscraper_FillLight");
            fillLightGo.transform.parent = office.transform;
            fillLightGo.transform.localPosition = new Vector3(0f, 1.8f, 0f);

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.Undo.RegisterCreatedObjectUndo(fillLightGo, "Gerar Luz de Preenchimento");
            }
#endif

            Light fillLight = fillLightGo.AddComponent<Light>();
            fillLight.type = LightType.Point;
            fillLight.color = new Color(1.0f, 0.97f, 0.93f); // Luz quente rebatida suave
            fillLight.intensity = 0.9f; // Intensidade que clareia todo o interior
            fillLight.range = 15f;
            fillLight.shadows = LightShadows.None; // Sem sombras para máxima performance e preenchimento suave
        }
    }

    private static void FindWindowsRecursive(Transform parent, List<Transform> windows)
    {
        if (parent.name.Contains("WallWindow") || parent.name.Contains("Windows") || parent.name.Contains("Window"))
        {
            // Evita outdoors, luzes, portas (como DoorWindow)
            if (!parent.name.Contains("Billboard") && !parent.name.Contains("Light") && !parent.name.Contains("Door"))
            {
                // Se for "Windows" (vidro), só adiciona se não houver um "WallWindow" no mesmo pai (para evitar duplicatas)
                if (parent.name.Contains("Windows") && parent.parent != null)
                {
                    Transform wallWindowSibling = parent.parent.Find("WallWindow");
                    if (wallWindowSibling != null)
                    {
                        goto searchChildren;
                    }
                }
                windows.Add(parent);
            }
        }

    searchChildren:
        foreach (Transform child in parent)
        {
            FindWindowsRecursive(child, windows);
        }
    }

    public static void FindBillboardsRecursive(Transform parent, List<Transform> billboards)
    {
        if (parent.name == "Skyscraper_Billboard")
        {
            billboards.Add(parent);
        }
        foreach (Transform child in parent)
        {
            FindBillboardsRecursive(child, billboards);
        }
    }

    public static void FindWindowLightsRecursive(Transform parent, List<Transform> windowLights)
    {
        if (parent.name == "Skyscraper_WindowLight")
        {
            windowLights.Add(parent);
        }
        foreach (Transform child in parent)
        {
            FindWindowLightsRecursive(child, windowLights);
        }
    }

    public static void FindFillLightsRecursive(Transform parent, List<Transform> fillLights)
    {
        if (parent.name == "Skyscraper_FillLight")
        {
            fillLights.Add(parent);
        }
        foreach (Transform child in parent)
        {
            FindFillLightsRecursive(child, fillLights);
        }
    }

    public static void RemoveOldLights()
    {
        Light[] allLights = GameObject.FindObjectsOfType<Light>();
        foreach (Light l in allLights)
        {
            if (l.gameObject.name.Contains("Skyscraper_WindowLight") || l.gameObject.name.Contains("Skyscraper_FillLight"))
                continue;

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.Undo.RecordObject(l, "Desativar Luz Antiga");
            }
#endif
            l.enabled = false;

            if (Application.isPlaying)
            {
                Destroy(l);
            }
        }

        // Define a iluminação ambiente para um tom azul-celeste claro (representando a luz do céu do dia)
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.38f, 0.43f, 0.5f);
    }

    public static void RestoreMissingWindows(GameObject office)
    {
        if (office == null) return;

        Transform wallWindowT = office.transform.Find("WallWindow");
        Transform windowsT = office.transform.Find("Windows");

        // Se já existirem no office, garante a posição correta
        if (wallWindowT != null)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.Undo.RecordObject(wallWindowT, "Ajustar Posição WallWindow");
            }
#endif
            wallWindowT.localPosition = new Vector3(-4.255f, 1.023f, 2.824f);
            wallWindowT.localRotation = new Quaternion(-0.2113091f, 0.7848855f, -0.36599812f, 0.4531539f);
            wallWindowT.localScale = Vector3.one;
        }
        else
        {
            // Se não existe sob o office, busca na cena para ver se está no lugar errado
            GameObject existingWallWindow = GameObject.Find("WallWindow");
            if (existingWallWindow != null && existingWallWindow.transform.parent != office.transform)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying)
                {
                    UnityEditor.Undo.SetTransformParent(existingWallWindow.transform, office.transform, "Mover WallWindow para Props");
                }
                else
                {
                    existingWallWindow.transform.parent = office.transform;
                }
#else
                existingWallWindow.transform.parent = office.transform;
#endif
                existingWallWindow.transform.localPosition = new Vector3(-4.255f, 1.023f, 2.824f);
                existingWallWindow.transform.localRotation = new Quaternion(-0.2113091f, 0.7848855f, -0.36599812f, 0.4531539f);
                existingWallWindow.transform.localScale = Vector3.one;
                wallWindowT = existingWallWindow.transform;
            }
            else
            {
                // Instancia do Prefab
                GameObject prefab = null;
#if UNITY_EDITOR
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MarpaStudio/Built-In/Prefabs/WallWindow.prefab");
#endif
                if (prefab != null)
                {
                    GameObject instance;
#if UNITY_EDITOR
                    if (!Application.isPlaying)
                    {
                        instance = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab);
                        UnityEditor.Undo.RegisterCreatedObjectUndo(instance, "Restore WallWindow");
                    }
                    else
                    {
                        instance = Instantiate(prefab);
                    }
#else
                    instance = Instantiate(prefab);
#endif
                    instance.name = "WallWindow";
                    instance.transform.parent = office.transform;
                    instance.transform.localPosition = new Vector3(-4.255f, 1.023f, 2.824f);
                    instance.transform.localRotation = new Quaternion(-0.2113091f, 0.7848855f, -0.36599812f, 0.4531539f);
                    instance.transform.localScale = Vector3.one;
                    wallWindowT = instance.transform;
                }
            }
        }

        if (windowsT != null)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.Undo.RecordObject(windowsT, "Ajustar Posição Windows");
            }
#endif
            windowsT.localPosition = new Vector3(-4.2972183f, 0.94280237f, 2.7361622f);
            windowsT.localRotation = new Quaternion(-0.2113091f, 0.7848855f, -0.36599812f, 0.4531539f);
            windowsT.localScale = Vector3.one;
        }
        else
        {
            // Se não existe sob o office, busca na cena
            GameObject existingWindows = GameObject.Find("Windows");
            if (existingWindows != null && existingWindows.transform.parent != office.transform)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying)
                {
                    UnityEditor.Undo.SetTransformParent(existingWindows.transform, office.transform, "Mover Windows para Props");
                }
                else
                {
                    existingWindows.transform.parent = office.transform;
                }
#else
                existingWindows.transform.parent = office.transform;
#endif
                existingWindows.transform.localPosition = new Vector3(-4.2972183f, 0.94280237f, 2.7361622f);
                existingWindows.transform.localRotation = new Quaternion(-0.2113091f, 0.7848855f, -0.36599812f, 0.4531539f);
                existingWindows.transform.localScale = Vector3.one;
                windowsT = existingWindows.transform;
            }
            else
            {
                // Instancia do Prefab
                GameObject prefab = null;
#if UNITY_EDITOR
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MarpaStudio/Built-In/Prefabs/Windows.prefab");
#endif
                if (prefab != null)
                {
                    GameObject instance;
#if UNITY_EDITOR
                    if (!Application.isPlaying)
                    {
                        instance = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab);
                        UnityEditor.Undo.RegisterCreatedObjectUndo(instance, "Restore Windows");
                    }
                    else
                    {
                        instance = Instantiate(prefab);
                    }
#else
                    instance = Instantiate(prefab);
#endif
                    instance.name = "Windows";
                    instance.transform.parent = office.transform;
                    instance.transform.localPosition = new Vector3(-4.2972183f, 0.94280237f, 2.7361622f);
                    instance.transform.localRotation = new Quaternion(-0.2113091f, 0.7848855f, -0.36599812f, 0.4531539f);
                    instance.transform.localScale = Vector3.one;
                    windowsT = instance.transform;
                }
            }
        }
    }

    public static void CleanDuplicateInteractiveDoors(GameObject office)
    {
        if (office == null) return;
        InteractiveDoor[] doors = office.GetComponentsInChildren<InteractiveDoor>(true);
        foreach (InteractiveDoor door in doors)
        {
            if (door.transform.parent != null && door.transform.parent.GetComponentInParent<InteractiveDoor>() != null)
            {
                if (Application.isPlaying)
                    Destroy(door);
                else
                {
#if UNITY_EDITOR
                    UnityEditor.Undo.DestroyObjectImmediate(door);
#endif
                }
            }
        }
    }
}
