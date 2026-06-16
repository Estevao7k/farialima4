using UnityEngine;
using System.Collections.Generic;

public class OfficeReplicator : MonoBehaviour
{
    [Header("Configurações")]
    public GameObject officeParent;       // O objeto "Props" que contém o escritório original
    public GameObject connectingDoor;      // O objeto "Door" (Porta A) que serve como primeira conexão
    public GameObject secondDoor;          // O objeto "DoorWindow" (Porta B) para continuar a cadeia
    
    [Range(1, 10)]
    public int replicaCount = 3;           // Quantidade de escritórios réplicas a criar em cadeia

    private List<GameObject> activeReplicas = new List<GameObject>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void OnSceneLoad()
    {
        // Cria um gerenciador de duplicação dinamicamente ao iniciar o jogo
        GameObject manager = new GameObject("OfficeReplicatorManager");
        manager.AddComponent<OfficeReplicator>();
        DontDestroyOnLoad(manager);
    }

    void Start()
    {
        // 1. Corrige colisores nas paredes, lâmpadas e tetos
        FixWallColliders();
        FixLampColliders();
        FixCeilingColliders();

        // 2. Remove as luzes antigas
        RemoveOldLights();

        if (officeParent == null) officeParent = GameObject.Find("Props");
        if (connectingDoor == null) connectingDoor = GameObject.Find("Door");
        if (secondDoor == null) secondDoor = GameObject.Find("DoorWindow");

        if (officeParent == null || connectingDoor == null)
        {
            Destroy(gameObject);
            return;
        }

        // Restaura as janelas ausentes no escritório principal
        RestoreMissingWindows(officeParent);

        // Limpa scripts InteractiveDoor duplicados/aninhados em partes de portas (como o vidro)
        CleanDuplicateInteractiveDoors(officeParent);

        // Configura a porta A original
        SetupInteractiveDoor(connectingDoor);

        // Gera visões de arranha-céu no escritório principal
        CreateSkyscraperViews(officeParent);

        // Configura a porta B original se existir
        if (secondDoor != null)
        {
            SetupInteractiveDoor(secondDoor);
        }

        // Se as réplicas já foram geradas na cena através do Editor, elas já estão posicionadas
        GameObject existingReplica = GameObject.Find("Props_Replica_1");
        if (existingReplica != null)
        {
            Debug.Log("[OfficeReplicator] Cadeia de réplicas pré-existente na cena. Ativando portas...");
            InitializeExistingInteractiveDoors();
            return;
        }

        // Se não existe, gera a cadeia dinamicamente em tempo de execução
        GenerateOfficeChain();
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

    void InitializeExistingInteractiveDoors()
    {
        GameObject[] allObjects = GameObject.FindObjectsOfType<GameObject>();
        foreach (GameObject go in allObjects)
        {
            if (go.name == "Door" || go.name == "DoorWindow")
            {
                SetupInteractiveDoor(go);
            }
        }
    }

    public void GenerateOfficeChain()
    {
        ClearActiveReplicas();

        GameObject currentOffice = officeParent;
        GameObject exitDoor = connectingDoor; // O ponto de saída do escritório atual
        GameObject ceiling = FindCeiling();

        for (int i = 0; i < replicaCount; i++)
        {
            // 1. Instancia o próximo escritório na cadeia
            GameObject nextOffice = Instantiate(officeParent);
            nextOffice.name = $"Props_Replica_{i + 1}";
            activeReplicas.Add(nextOffice);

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
                nextCeiling.name = $"Ceiling_Replica_{i + 1}";
                nextCeiling.transform.parent = nextOffice.transform;
                activeReplicas.Add(nextCeiling);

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

            // 2. Encontra as portas no clone
            Transform clonedDoorATransform = FindChildRecursive(nextOffice.transform, "Door");
            Transform clonedDoorBTransform = FindChildRecursive(nextOffice.transform, "DoorWindow");

            if (clonedDoorATransform == null)
            {
                Debug.LogError($"[OfficeReplicator] Porta 'Door' não encontrada no clone {i + 1}!");
                break;
            }

            GameObject clonedDoorA = clonedDoorATransform.gameObject;

            // 3. Encontra a parede de vão correspondente
            GameObject exitWall = FindClosestWallToInHierarchy(exitDoor, currentOffice.transform);
            GameObject entryWall = FindClosestWallToInHierarchy(clonedDoorA, nextOffice.transform);

            // 4. Alinhamento Matemático Correto no Espaço Global (Mundo Y)
            Quaternion cloneRotation = Quaternion.Euler(0f, 180f, 0f) * currentOffice.transform.rotation;
            
            // Calcula o vetor de offset do entryWall em relação à raiz original e rotaciona-o
            Vector3 refOffset = entryWall.transform.position - nextOffice.transform.position;
            Vector3 rotatedOffset = cloneRotation * Quaternion.Inverse(nextOffice.transform.rotation) * refOffset;

            // Posição final do clone
            Vector3 clonePosition = exitWall.transform.position - rotatedOffset;

            nextOffice.transform.rotation = cloneRotation;
            nextOffice.transform.position = clonePosition;

            // 5. Destrói a porta de entrada física do clone para usar a porta do anterior
            Destroy(clonedDoorA);

            // 6. Limpa sobreposições exatas de paredes e objetos no portal
            RemoveOverlappingObjects(currentOffice, nextOffice);

            // Configura a porta atual de saída
            SetupInteractiveDoor(exitDoor);

            // 7. Prepara para a próxima iteração
            currentOffice = nextOffice;
            if (clonedDoorBTransform != null)
            {
                exitDoor = clonedDoorBTransform.gameObject;
                SetupInteractiveDoor(exitDoor);
            }
            else
            {
                break; // Sem Porta B, termina a cadeia
            }
        }

        // Garante que todas as lâmpadas e tetos nas novas réplicas tenham colisor
        FixLampColliders();
        FixCeilingColliders();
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

        // Destrói tetos réplicas soltos
        GameObject[] allObjects = GameObject.FindObjectsOfType<GameObject>();
        foreach (GameObject go in allObjects)
        {
            if (go.name.StartsWith("Ceiling_Replica_"))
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
