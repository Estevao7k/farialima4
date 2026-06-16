using UnityEngine;

public class InteractiveDoor : MonoBehaviour
{
    public enum HingeSide { Left, Right }

    [Header("Configurações de Interação")]
    public float interactionDistance = 3.5f;
    public float openAngle = -90f; // Negativo abre para fora/dentro dependendo da orientação
    public float speed = 5f;
    public KeyCode interactKey = KeyCode.E;

    [Header("Configurações da Dobradiça (Hinge)")]
    public HingeSide hingeSide = HingeSide.Left;

    private bool isOpen = false;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private Vector3 pivotOffset;
    
    private float currentAngle = 0f;
    private float targetAngle = 0f;
    private PlayerMovement player;

    void Start()
    {
        // Se um pai possui o componente InteractiveDoor, esta é uma sub-parte (como o vidro da janela da porta)
        // e deve herdar a rotação do pai automaticamente, sem rodar a sua própria lógica.
        if (transform.parent != null && transform.parent.GetComponentInParent<InteractiveDoor>() != null)
        {
            Destroy(this);
            return;
        }

        startPosition = transform.localPosition;
        startRotation = transform.localRotation;

        // 1. Encontra os limites da malha (Mesh) para calcular a dobradiça (pivot)
        MeshFilter filter = GetComponent<MeshFilter>();
        if (filter == null)
        {
            filter = GetComponentInChildren<MeshFilter>();
        }

        if (filter != null && filter.sharedMesh != null)
        {
            Bounds bounds = filter.sharedMesh.bounds;
            
            // Transforma os limites locais do sub-objeto para o espaço local da porta pai
            Vector3 localMin = transform.InverseTransformPoint(filter.transform.TransformPoint(bounds.min));
            Vector3 localMax = transform.InverseTransformPoint(filter.transform.TransformPoint(bounds.max));
            Vector3 localSize = Vector3.Scale(bounds.size, filter.transform.localScale);

            // Detecta qual eixo é a largura da porta
            if (localSize.x > localSize.z)
            {
                float hingeX = (hingeSide == HingeSide.Left) ? localMin.x : localMax.x;
                pivotOffset = new Vector3(hingeX, 0f, 0f);
            }
            else
            {
                float hingeZ = (hingeSide == HingeSide.Left) ? localMin.z : localMax.z;
                pivotOffset = new Vector3(0f, 0f, hingeZ);
            }
        }
        else
        {
            pivotOffset = new Vector3((hingeSide == HingeSide.Left) ? -0.5f : 0.5f, 0f, 0f);
        }

        // 2. Adiciona o BoxCollider automaticamente se não existir
        // Remove MeshCollider inválido/vazio que possa ter sido adicionado incorretamente nas portas
        MeshCollider invalidMeshCol = GetComponent<MeshCollider>();
        if (invalidMeshCol != null)
        {
            if (Application.isPlaying)
                Destroy(invalidMeshCol);
            else
                DestroyImmediate(invalidMeshCol);
        }

        BoxCollider col = GetComponent<BoxCollider>();
        if (col == null)
        {
            col = gameObject.AddComponent<BoxCollider>();
            if (filter != null && filter.sharedMesh != null)
            {
                if (filter.transform != transform)
                {
                    Vector3 localCenter = transform.InverseTransformPoint(filter.transform.TransformPoint(filter.sharedMesh.bounds.center));
                    Vector3 localSize = Vector3.Scale(filter.sharedMesh.bounds.size, filter.transform.localScale);
                    col.center = localCenter;
                    col.size = localSize;
                }
                else
                {
                    col.center = filter.sharedMesh.bounds.center;
                    col.size = filter.sharedMesh.bounds.size;
                }
            }
            else
            {
                col.size = new Vector3(1f, 2.2f, 0.1f);
                col.center = new Vector3(0f, 1.1f, 0f);
            }
        }

        player = FindObjectOfType<PlayerMovement>();
    }

    private bool isLookingAtThis = false;

    void Update()
    {
        if (player == null)
        {
            player = FindObjectOfType<PlayerMovement>();
        }

        // Tenta pegar a câmera de forma prioritária a partir do jogador controlado ativo
        Camera cam = null;
        if (player != null)
        {
            cam = player.GetComponentInChildren<Camera>();
        }
        if (cam == null) cam = Camera.main;
        if (cam == null) cam = FindObjectOfType<Camera>();

        isLookingAtThis = false;

        if (cam != null)
        {
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            RaycastHit[] hits = Physics.RaycastAll(ray, interactionDistance);

            float closestDist = float.MaxValue;
            RaycastHit closestHit = default;
            bool foundValid = false;

            foreach (RaycastHit hit in hits)
            {
                // Ignora o jogador (evita colidir com o próprio corpo/hitbox)
                if (hit.transform.GetComponentInParent<PlayerMovement>() != null || hit.transform.CompareTag("Player"))
                    continue;

                // Ignora triggers
                if (hit.collider.isTrigger)
                    continue;

                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    closestHit = hit;
                    foundValid = true;
                }
            }

            if (foundValid)
            {
                if (closestHit.transform == transform || closestHit.transform.IsChildOf(transform))
                {
                    isLookingAtThis = true;
                }
            }
        }

        // Se estiver olhando para a porta e pressionar a tecla de interação, abre/fecha
        if (isLookingAtThis)
        {
            if (Input.GetKeyDown(interactKey))
            {
                ToggleDoor();
            }
        }

        // Suaviza o ângulo atual
        currentAngle = Mathf.Lerp(currentAngle, targetAngle, Time.deltaTime * speed);

        // Aplica a rotação ao redor do ponto de dobradiça
        Quaternion Q = Quaternion.Euler(0f, currentAngle, 0f);
        transform.localRotation = startRotation * Q;
        
        // Translada a porta compensando a escala local do objeto
        Vector3 scaledPivot = Vector3.Scale(pivotOffset, transform.localScale);
        transform.localPosition = startPosition + startRotation * scaledPivot - transform.localRotation * scaledPivot;
    }

    void OnGUI()
    {
        if (isLookingAtThis)
        {
            // Desenha a tooltip na tela logo abaixo da mira
            string text = isOpen ? "Aperte E para Fechar a Porta" : "Aperte E para Abrir a Porta";
            
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontSize = 18;
            style.normal.textColor = Color.white;
            style.fontStyle = FontStyle.Bold;

            // Fundo preto translúcido para leitura fácil
            GUIStyle bgStyle = new GUIStyle(GUI.skin.box);
            bgStyle.normal.background = Texture2D.whiteTexture;

            float width = 280f;
            float height = 40f;
            float x = (Screen.width - width) / 2f;
            float y = (Screen.height - height) / 2f + 40f; // Exibe logo abaixo da bolinha central

            Color oldColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f); // Fundo preto com 60% opacidade
            GUI.Box(new Rect(x - 5, y - 5, width + 10, height + 10), "", bgStyle);

            GUI.color = Color.white;
            GUI.Label(new Rect(x, y, width, height), text, style);
            GUI.color = oldColor;
        }
    }

    public void ToggleDoor()
    {
        isOpen = !isOpen;
        targetAngle = isOpen ? openAngle : 0f;
    }
}
