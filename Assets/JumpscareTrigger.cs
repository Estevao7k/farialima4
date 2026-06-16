using System.Collections;
using UnityEngine;

// Dispara um jumpscare (imagem em tela cheia + grito) quando o jogador
// cruza a zona de trigger posicionada na porta principal.
// Anexe este script a um GameObject vazio com um BoxCollider marcado como "Is Trigger".
[RequireComponent(typeof(AudioSource))]
public class JumpscareTrigger : MonoBehaviour
{
    [Header("Assets do Susto")]
    public Texture2D scareImage;   // arraste a imagem; se vazio, usa fallback vermelho
    public AudioClip scareSound;   // arraste o grito

    [Header("Configurações")]
    public float duration = 1.2f;  // tempo que a imagem fica na tela
    public bool onlyOnce = true;   // dispara uma vez só

    private AudioSource audioSource;
    private bool hasTriggered = false;
    private bool showImage = false;

    // Facilita o setup no editor: ao adicionar o componente, força o collider a ser trigger
    void Reset()
    {
        Collider col = GetComponent<Collider>();
        if (col != null) col.isTrigger = true;
    }

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f; // som 2D, toca igual em qualquer posição
    }

    void OnTriggerEnter(Collider other)
    {
        // Detecta o jogador pelo mesmo critério usado em InteractiveDoor
        bool isPlayer = other.GetComponentInParent<PlayerMovement>() != null
                        || other.CompareTag("Player");
        if (!isPlayer) return;
        if (onlyOnce && hasTriggered) return;

        hasTriggered = true;
        StartCoroutine(DoJumpscare());
    }

    IEnumerator DoJumpscare()
    {
        if (scareSound != null) audioSource.PlayOneShot(scareSound);
        showImage = true;
        yield return new WaitForSeconds(duration);
        showImage = false;
    }

    void OnGUI()
    {
        if (!showImage) return;
        Rect tela = new Rect(0, 0, Screen.width, Screen.height);

        if (scareImage != null)
        {
            GUI.DrawTexture(tela, scareImage, ScaleMode.ScaleAndCrop);
        }
        else
        {
            // Fallback enquanto a imagem não estiver atribuída
            Color old = GUI.color;
            GUI.color = Color.red;
            GUI.DrawTexture(tela, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
