using UnityEngine;

public class MouseLook : MonoBehaviour
{
    public float mouseSensitivity = 100f;
    public Transform playerBody;

    [Header("Câmera Primeira Pessoa (estilo CS2)")]
    public Transform headBone;
    public Vector3 eyeOffset = new Vector3(0f, 0.1f, 0.15f);

    float xRotation = 0f;
    Renderer[] headRenderers;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;

        Camera cam = GetComponent<Camera>();
        if (cam != null)
        {
            cam.nearClipPlane = 0.1f;
            cam.fieldOfView = 68f;
        }

        // Esconde a cabeça da câmera mas mantém a sombra (ShadowsOnly)
        if (headBone != null)
        {
            headRenderers = headBone.GetComponentsInChildren<Renderer>();
            foreach (Renderer r in headRenderers)
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }
    }

    void LateUpdate()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * Time.deltaTime;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity * Time.deltaTime;

        // Pitch (vertical) — limitado para não virar de cabeça pra baixo
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -80f, 80f);

        // Yaw (horizontal) — gira o corpo do player
        playerBody.Rotate(Vector3.up * mouseX);

        // Posiciona a câmera onde ficam os olhos do personagem
        // Usa a posição do bone da cabeça + offset para os olhos
        Vector3 eyePos = headBone != null
            ? headBone.position + playerBody.up * eyeOffset.y + playerBody.forward * eyeOffset.z
            : playerBody.position + Vector3.up * 1.6f;
        transform.position = eyePos;

        // Aplica rotação completa na câmera (pitch + yaw do player)
        transform.rotation = Quaternion.Euler(xRotation, playerBody.eulerAngles.y, 0f);
    }

    void OnGUI()
    {
        // Desenha a bolinha (retícula) no centro da tela
        float size = 6f;
        float x = (Screen.width - size) / 2f;
        float y = (Screen.height - size) / 2f;

        // Estilo simples para desenhar a bolinha branca
        GUIStyle style = new GUIStyle();
        style.normal.background = Texture2D.whiteTexture;

        Color oldColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0.8f); // Branco com opacidade de 80%
        GUI.Box(new Rect(x, y, size, size), "", style);
        GUI.color = oldColor;
    }
}