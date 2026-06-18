using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tela de morte: quando um demônio alcança o estagiário, congela o jogo, mostra uma imagem em
// tela cheia + grito (estilo JumpscareTrigger) com a mensagem "SE FUDEU" em letras garrafais
// (fonte Pricedown, se atribuída) e reinicia a fase.
//
// Adicione este componente a um GameObject na cena e atribua os assets no Inspector.
[RequireComponent(typeof(AudioSource))]
public class TelaDeMorte : MonoBehaviour
{
    public static TelaDeMorte Instance { get; private set; }

    [Header("Assets da Morte")]
    public Texture2D imagemMorte;   // imagem em tela cheia (se vazia, usa fundo vermelho)
    public AudioClip somGrito;      // grito da morte
    public Font fontePricedown;     // arraste Pricedown.ttf aqui (se vazio, usa fonte padrão em negrito)

    [Header("Mensagem")]
    public string mensagem = "SE FUDEU";
    public Color corMensagem = new Color(0.85f, 0f, 0f, 1f);
    public int tamanhoFonte = 130;

    [Header("Tempo")]
    public float tempoAteReiniciar = 3.5f;  // segundos (tempo real) antes de recarregar a fase
    public bool permitirPularComTecla = true;

    private AudioSource audioSource;
    private bool morto = false;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f; // som 2D
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Chamado pelo demônio ao alcançar o jogador
    public void Morrer()
    {
        if (morto) return;
        morto = true;
        StartCoroutine(SequenciaDeMorte());
    }

    IEnumerator SequenciaDeMorte()
    {
        // Congela o jogo e o controle do jogador
        CongelarJogador();
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (somGrito != null) audioSource.PlayOneShot(somGrito);

        float t = 0f;
        while (t < tempoAteReiniciar)
        {
            if (permitirPularComTecla &&
                (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0)))
                break;
            t += Time.unscaledDeltaTime;
            yield return null;
        }

        Reiniciar();
    }

    void CongelarJogador()
    {
        PlayerMovement pm = FindObjectOfType<PlayerMovement>();
        if (pm != null)
        {
            pm.enabled = false;
            MouseLook ml = pm.GetComponentInChildren<MouseLook>();
            if (ml != null) ml.enabled = false;
        }
    }

    void Reiniciar()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Scene cena = SceneManager.GetActiveScene();
        SceneManager.LoadScene(cena.buildIndex >= 0 ? cena.buildIndex : 0);
    }

    void OnGUI()
    {
        if (!morto) return;

        Rect tela = new Rect(0, 0, Screen.width, Screen.height);

        // Fundo / imagem
        if (imagemMorte != null)
        {
            GUI.DrawTexture(tela, imagemMorte, ScaleMode.ScaleAndCrop);
        }
        else
        {
            Color old = GUI.color;
            GUI.color = new Color(0.4f, 0f, 0f, 1f);
            GUI.DrawTexture(tela, Texture2D.whiteTexture);
            GUI.color = old;
        }

        // Mensagem "SE FUDEU"
        GUIStyle estilo = new GUIStyle();
        estilo.alignment = TextAnchor.MiddleCenter;
        estilo.fontSize = tamanhoFonte;
        estilo.fontStyle = FontStyle.Bold;
        estilo.normal.textColor = corMensagem;
        if (fontePricedown != null) estilo.font = fontePricedown;

        // Sombra para destacar
        Color oldc = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(6, 6, Screen.width, Screen.height), mensagem, estilo);
        GUI.color = oldc;
        GUI.Label(tela, mensagem, estilo);

        // Dica de reinício
        if (permitirPularComTecla)
        {
            GUIStyle dica = new GUIStyle();
            dica.alignment = TextAnchor.LowerCenter;
            dica.fontSize = 22;
            dica.normal.textColor = Color.white;
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height - 40),
                "Pressione ESPAÇO para tentar de novo", dica);
        }
    }
}
