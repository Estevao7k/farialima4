using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class OfficeReplicaEditor
{
    [MenuItem("Tools/Gerar Réplica do Escritório (Cena)")]
    static void GenerateReplica()
    {
        GameObject officeParent = GameObject.Find("Props");
        GameObject connectingDoor = GameObject.Find("Door");
        GameObject secondDoor = GameObject.Find("DoorWindow");
        GameObject ceiling = OfficeReplicator.FindCeiling();

        if (officeParent == null || connectingDoor == null)
        {
            EditorUtility.DisplayDialog("Erro", "Não foi possível encontrar os GameObjects 'Props' ou 'Door' na cena ativa!", "OK");
            return;
        }

        // Restaura as janelas ausentes no escritório principal
        OfficeReplicator.RestoreMissingWindows(officeParent);

        // Limpa scripts InteractiveDoor duplicados/aninhados em partes de portas
        OfficeReplicator.CleanDuplicateInteractiveDoors(officeParent);

        // Encontra ou cria o replicador para saber a quantidade da cadeia
        OfficeReplicator replicator = Object.FindObjectOfType<OfficeReplicator>();
        if (replicator == null)
        {
            GameObject manager = GameObject.Find("OfficeReplicatorManager");
            if (manager == null)
            {
                manager = new GameObject("OfficeReplicatorManager");
            }
            replicator = manager.AddComponent<OfficeReplicator>();
            replicator.replicaCount = 3; // Valor padrão de 3 para o usuário
        }

        // 1. Corrige colisores nas paredes de porta na cena, lâmpadas e tetos
        OfficeReplicator.FixWallColliders();
        OfficeReplicator.FixLampColliders();
        OfficeReplicator.FixCeilingColliders();

        // Remove as luzes antigas da cena
        OfficeReplicator.RemoveOldLights();

        // 2. Limpa réplicas anteriores se existirem
        ClearReplicaInternal();

        // 3. Garante que a porta A original e porta B original tenham comportamento configurado
        SetupInteractiveDoorEditor(connectingDoor);
        if (secondDoor != null)
        {
            SetupInteractiveDoorEditor(secondDoor);
        }

        // Gera visões de arranha-céu no escritório principal no Editor
        OfficeReplicator.CreateSkyscraperViews(officeParent);

        GameObject currentOffice = officeParent;
        GameObject exitDoor = connectingDoor;

        for (int i = 0; i < replicator.replicaCount; i++)
        {
            GameObject nextOffice = Object.Instantiate(officeParent);
            nextOffice.name = $"Props_Replica_{i + 1}";
            Undo.RegisterCreatedObjectUndo(nextOffice, "Gerar Réplica do Escritório");

            // Gera visões de arranha-céu na réplica
            OfficeReplicator.CreateSkyscraperViews(nextOffice);

            // Se existir o teto original na cena ou prefab, duplica-o e aninha-o no clone correspondente
            GameObject nextCeiling = null;
            if (ceiling != null)
            {
                nextCeiling = Object.Instantiate(ceiling);
            }
            else
            {
                GameObject ceilingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MarpaStudio/Built-In/Prefabs/Ceiling.prefab");
                if (ceilingPrefab != null)
                {
                    nextCeiling = Object.Instantiate(ceilingPrefab);
                }
            }

            if (nextCeiling != null)
            {
                nextCeiling.name = $"Ceiling_Replica_{i + 1}";
                nextCeiling.transform.parent = nextOffice.transform;
                Undo.RegisterCreatedObjectUndo(nextCeiling, "Gerar Teto da Réplica");

                // Calcula a transformação relativa no Editor
                Vector3 ceilingLocalPos;
                Quaternion ceilingLocalRot;

                if (ceiling != null && OfficeReplicator.IsInScene(ceiling))
                {
                    ceilingLocalPos = officeParent.transform.InverseTransformPoint(ceiling.transform.position);
                    ceilingLocalRot = Quaternion.Inverse(officeParent.transform.rotation) * ceiling.transform.rotation;
                }
                else
                {
                    ceilingLocalPos = officeParent.transform.InverseTransformPoint(officeParent.transform.position + Vector3.up * -0.021f);
                    ceilingLocalRot = Quaternion.Inverse(officeParent.transform.rotation);
                }

                nextCeiling.transform.localPosition = ceilingLocalPos;
                nextCeiling.transform.localRotation = ceilingLocalRot;
            }

            // Encontra as portas no clone
            Transform clonedDoorATransform = FindChildRecursive(nextOffice.transform, "Door");
            Transform clonedDoorBTransform = FindChildRecursive(nextOffice.transform, "DoorWindow");

            if (clonedDoorATransform == null)
            {
                Debug.LogError($"[OfficeReplicaEditor] Porta 'Door' não encontrada no clone {i + 1}!");
                break;
            }

            GameObject clonedDoorA = clonedDoorATransform.gameObject;

            // Encontra as paredes correspondentes
            GameObject exitWall = FindClosestWallToInHierarchyEditor(exitDoor, currentOffice.transform);
            GameObject entryWall = FindClosestWallToInHierarchyEditor(clonedDoorA, nextOffice.transform);

            // Alinhamento global e rotação de 180º
            Quaternion cloneRotation = Quaternion.Euler(0f, 180f, 0f) * currentOffice.transform.rotation;
            
            // Calcula o vetor de offset do entryWall em relação à raiz original e rotaciona
            Vector3 refOffset = entryWall.transform.position - nextOffice.transform.position;
            Vector3 rotatedOffset = cloneRotation * Quaternion.Inverse(nextOffice.transform.rotation) * refOffset;

            // Posição final do clone
            Vector3 clonePosition = exitWall.transform.position - rotatedOffset;

            nextOffice.transform.rotation = cloneRotation;
            nextOffice.transform.position = clonePosition;

            // Destrói a porta física clonada
            Undo.DestroyObjectImmediate(clonedDoorA);

            // Limpa as paredes e objetos sobrepostos na divisa
            OfficeReplicator.RemoveOverlappingObjects(currentOffice, nextOffice);

            // Configura a porta atual de saída
            SetupInteractiveDoorEditor(exitDoor);

            // Prepara referências para o próximo escritório na cadeia
            currentOffice = nextOffice;
            if (clonedDoorBTransform != null)
            {
                exitDoor = clonedDoorBTransform.gameObject;
                SetupInteractiveDoorEditor(exitDoor);
            }
            else
            {
                break; // Sem Porta B, encerra a geração da cadeia
            }
        }

        // Garante que todas as lâmpadas e tetos nas novas réplicas tenham colisor
        OfficeReplicator.FixLampColliders();
        OfficeReplicator.FixCeilingColliders();

        // Marca a cena como modificada para salvar
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        Debug.Log($"[OfficeReplicaEditor] Cadeia de {replicator.replicaCount} réplicas gerada no Editor com teto e lâmpadas!");
        EditorUtility.DisplayDialog("Sucesso", $"Cadeia de {replicator.replicaCount} escritórios (com teto e lâmpadas) gerada na cena!", "OK");
    }

    [MenuItem("Tools/Limpar Réplica do Escritório (Cena)")]
    static void ClearReplica()
    {
        GameObject officeParent = GameObject.Find("Props");
        if (officeParent != null)
        {
            OfficeReplicator.RestoreMissingWindows(officeParent);
        }

        if (ClearReplicaInternal())
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[OfficeReplicaEditor] Réplica do escritório removida no Editor.");
            EditorUtility.DisplayDialog("Sucesso", "Réplica do escritório removida com sucesso!", "OK");
        }
        else
        {
            EditorUtility.DisplayDialog("Informação", "Nenhuma réplica encontrada na cena para remover.", "OK");
        }
    }

    static bool ClearReplicaInternal()
    {
        bool deletedAny = false;

        // Limpa billboards e luzes de janela no original
        GameObject officeParent = GameObject.Find("Props");
        if (officeParent != null)
        {
            System.Collections.Generic.List<Transform> billboards = new System.Collections.Generic.List<Transform>();
            OfficeReplicator.FindBillboardsRecursive(officeParent.transform, billboards);
            foreach (Transform b in billboards)
            {
                Undo.DestroyObjectImmediate(b.gameObject);
                deletedAny = true;
            }

            System.Collections.Generic.List<Transform> windowLights = new System.Collections.Generic.List<Transform>();
            OfficeReplicator.FindWindowLightsRecursive(officeParent.transform, windowLights);
            foreach (Transform wl in windowLights)
            {
                Undo.DestroyObjectImmediate(wl.gameObject);
                deletedAny = true;
            }

            System.Collections.Generic.List<Transform> fillLights = new System.Collections.Generic.List<Transform>();
            OfficeReplicator.FindFillLightsRecursive(officeParent.transform, fillLights);
            foreach (Transform fl in fillLights)
            {
                Undo.DestroyObjectImmediate(fl.gameObject);
                deletedAny = true;
            }
        }

        // Reativa as luzes antigas ao limpar a réplica
        Light[] allLights = GameObject.FindObjectsOfType<Light>();
        foreach (Light l in allLights)
        {
            if (l.gameObject.name.Contains("Skyscraper_WindowLight") || l.gameObject.name.Contains("Skyscraper_FillLight"))
                continue;

            Undo.RecordObject(l, "Reativar Luz Antiga");
            l.enabled = true;
            deletedAny = true;
        }

        // Restaura iluminação ambiente padrão
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
        
        // Limpa réplica legada se houver
        GameObject oldReplica = GameObject.Find("Props_Replica");
        if (oldReplica != null)
        {
            Undo.DestroyObjectImmediate(oldReplica);
            deletedAny = true;
        }

        // Limpa cadeia de réplicas
        int i = 0;
        while (true)
        {
            GameObject replica = GameObject.Find($"Props_Replica_{i + 1}");
            if (replica == null) break;
            Undo.DestroyObjectImmediate(replica);
            deletedAny = true;
            i++;
        }

        // Limpa tetos réplicas soltos se houver
        GameObject[] allObjects = GameObject.FindObjectsOfType<GameObject>();
        foreach (GameObject go in allObjects)
        {
            if (go.name.StartsWith("Ceiling_Replica_"))
            {
                Undo.DestroyObjectImmediate(go);
                deletedAny = true;
            }
        }

        return deletedAny;
    }

    static void SetupInteractiveDoorEditor(GameObject door)
    {
        InteractiveDoor interactive = door.GetComponent<InteractiveDoor>();
        if (interactive == null)
        {
            interactive = door.AddComponent<InteractiveDoor>();
            interactive.hingeSide = InteractiveDoor.HingeSide.Left;
            interactive.interactionDistance = 3.5f;
            interactive.speed = 4f;
        }
        interactive.openAngle = -120f;
        EditorUtility.SetDirty(door);
    }

    static GameObject FindClosestWallToEditor(GameObject target)
    {
        GameObject[] allObjects = GameObject.FindObjectsOfType<GameObject>();
        GameObject closestWall = null;
        float minDist = float.MaxValue;

        foreach (GameObject go in allObjects)
        {
            if (go.name.Contains("WallDoor") || go.name.Contains("WallDoorFlipped") || go.name.Contains("WallWindow"))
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

    static GameObject FindClosestWallToInHierarchyEditor(GameObject target, Transform root)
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

    static Transform FindChildRecursive(Transform parent, string name)
    {
        if (parent.name == name) return parent;

        foreach (Transform child in parent)
        {
            Transform found = FindChildRecursive(child, name);
            if (found != null) return found;
        }
        return null;
    }
}
