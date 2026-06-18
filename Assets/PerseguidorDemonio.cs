using UnityEngine;
using UnityEngine.AI;

// IA do demônio corporativo: persegue o estagiário por salas e corredores usando NavMeshAgent
// (com fallback de movimento direto caso o agente não esteja sobre o NavMesh). Ao alcançar o
// jogador, dispara a tela de morte.
//
// Detecção do player pelo MESMO critério do resto do projeto: GetComponentInParent<PlayerMovement>.
[RequireComponent(typeof(NavMeshAgent))]
public class PerseguidorDemonio : MonoBehaviour
{
    [Header("Perseguição")]
    public float velocidade = 3.2f;
    public float distanciaDeteccao = 25f;   // começa a perseguir dentro deste raio
    public float distanciaKill = 1.6f;      // alcançou o jogador -> morte
    public float intervaloReplanejamento = 0.25f;
    public float atrasoInicial = 2f;        // respiro: segundos antes de começar a caçar/matar

    [Header("Voo / hover")]
    public bool flutuante = true;
    public float alturaVoo = 0.6f;          // baseOffset do agente (demônio flutua)

    [Header("Animação (opcional)")]
    public Animator animator;               // se atribuído, dirige os estados
    public string paramAndando = "isWalking";
    public string trigerAtaque = "attack";

    // Sala dona deste demônio — quando ela é destruída (culling), o demônio se autodestrói.
    [HideInInspector] public GameObject salaDona;

    private NavMeshAgent agente;
    private Transform alvo;
    private float tempoProxPlano;
    private float tempoAtivacao;   // só caça/mata depois deste instante (respiro inicial)
    private bool atacou;

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        agente.speed = velocidade;
        agente.stoppingDistance = distanciaKill * 0.6f;
        agente.radius = 0.3f;
        agente.height = 1.5f;
        agente.baseOffset = flutuante ? alturaVoo : 0f;
        agente.autoBraking = false;
        tempoAtivacao = Time.time + atrasoInicial;
        if (animator == null) animator = GetComponentInChildren<Animator>();
        // Só dirige o Animator se houver um Controller (evita warnings de parâmetro inexistente)
        if (animator != null && animator.runtimeAnimatorController == null) animator = null;
    }

    public void DefinirAlvo(Transform t) { alvo = t; }

    void Update()
    {
        // Some junto com a sala que o gerou (sem vazar IA de sala removida)
        if (salaDona == null)
        {
            Destroy(gameObject);
            return;
        }

        if (alvo == null)
        {
            PlayerMovement pm = FindObjectOfType<PlayerMovement>();
            if (pm != null) alvo = pm.transform;
            if (alvo == null) return;
        }

        // Respiro inicial: nos primeiros segundos o demônio não caça nem mata
        bool ativo = Time.time >= tempoAtivacao;
        float dist = Vector3.Distance(transform.position, alvo.position);

        // Morte ao alcançar (só depois do respiro)
        if (ativo && dist <= distanciaKill)
        {
            Matar();
            return;
        }

        bool perseguindo = ativo && dist <= distanciaDeteccao;

        if (perseguindo)
        {
            if (agente.enabled && agente.isOnNavMesh)
            {
                if (Time.time >= tempoProxPlano)
                {
                    tempoProxPlano = Time.time + intervaloReplanejamento;
                    agente.speed = velocidade;
                    agente.SetDestination(alvo.position);
                }
            }
            else
            {
                // Fora do NavMesh: NUNCA anda reto pela parede. Tenta voltar para o NavMesh;
                // se não houver NavMesh por perto, fica parado (não mata do além).
                ReposicionarNoNavMesh();
            }
        }

        AtualizarAnimacao(perseguindo);
    }

    // Reposiciona o agente sobre o NavMesh mais próximo (evita travar fora da malha).
    void ReposicionarNoNavMesh()
    {
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
            agente.Warp(hit.position);
    }

    void AtualizarAnimacao(bool andando)
    {
        if (animator == null) return;
        if (!string.IsNullOrEmpty(paramAndando)) animator.SetBool(paramAndando, andando);
    }

    void Matar()
    {
        if (atacou) return;
        atacou = true;

        if (animator != null && !string.IsNullOrEmpty(trigerAtaque))
            animator.SetTrigger(trigerAtaque);

        if (TelaDeMorte.Instance != null)
            TelaDeMorte.Instance.Morrer();
        else
        {
            // Fallback mínimo: recarrega a fase
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }
    }
}
