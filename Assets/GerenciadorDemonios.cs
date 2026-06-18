using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Controla o spawn dos demônios nas salas geradas proceduralmente. Adicione este componente a um
// GameObject na cena (ex.: "GerenciadorDemonios") e atribua o prefab do demônio + parâmetros.
// O OfficeReplicator avisa este gerenciador sempre que uma sala nova é gerada.
public class GerenciadorDemonios : MonoBehaviour
{
    public static GerenciadorDemonios Instance { get; private set; }

    [Header("Liga/Desliga")]
    public bool ativarDemonios = false;     // DESLIGADO por padrão (ligue só quando o resto estiver OK)

    [Header("Prefab")]
    public GameObject prefabDemonio;        // arraste o prefab/modelo do demônio (Diablillo_)

    [Header("Spawn")]
    [Range(0f, 1f)] public float chanceDeSpawnPorSala = 0.6f;
    public int maxSimultaneos = 3;
    public bool naoSpawnarNaSalaInicial = true;

    [Header("Parâmetros repassados ao demônio")]
    public float velocidade = 3.2f;
    public float distanciaDeteccao = 25f;
    public float distanciaKill = 1.6f;
    public float escalaDemonio = 1f;

    private readonly List<PerseguidorDemonio> ativos = new List<PerseguidorDemonio>();
    private Transform alvoJogador;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        // Remove referências de demônios que já foram destruídos (com suas salas)
        for (int i = ativos.Count - 1; i >= 0; i--)
            if (ativos[i] == null) ativos.RemoveAt(i);
    }

    // Chamado pelo OfficeReplicator quando uma sala nova é gerada.
    // 'indiceSala' 0 = sala inicial. 'centroSala' = ponto aproximado de spawn (mundo).
    public void AoGerarSala(GameObject sala, int indiceSala, Vector3 centroSala)
    {
        if (!ativarDemonios) return;        // demônios desligados -> ninguém spawna, ninguém morre
        if (prefabDemonio == null || sala == null) return;
        if (naoSpawnarNaSalaInicial && indiceSala == 0) return;
        if (ativos.Count >= maxSimultaneos) return;
        if (Random.value > chanceDeSpawnPorSala) return;

        if (alvoJogador == null)
        {
            PlayerMovement pm = FindObjectOfType<PlayerMovement>();
            if (pm != null) alvoJogador = pm.transform;
        }

        // Tenta achar um ponto válido sobre o NavMesh próximo ao centro da sala
        Vector3 pos = centroSala;
        if (NavMesh.SamplePosition(centroSala, out NavMeshHit hit, 6f, NavMesh.AllAreas))
            pos = hit.position;

        GameObject go = Instantiate(prefabDemonio, pos, Quaternion.identity);
        go.transform.localScale = Vector3.one * escalaDemonio;
        go.name = $"Demonio_Sala_{indiceSala}";

        PerseguidorDemonio dem = go.GetComponent<PerseguidorDemonio>();
        if (dem == null) dem = go.AddComponent<PerseguidorDemonio>();
        dem.velocidade = velocidade;
        dem.distanciaDeteccao = distanciaDeteccao;
        dem.distanciaKill = distanciaKill;
        dem.salaDona = sala;
        dem.DefinirAlvo(alvoJogador);

        ativos.Add(dem);
    }
}
