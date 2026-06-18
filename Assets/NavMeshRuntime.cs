using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Faz o bake do NavMesh em tempo de execução, cobrindo as salas/corredores gerados
// dinamicamente. Usa o NavMeshBuilder (módulo base de IA) para ter controle total do raio do
// agente — assim o demônio passa pelos vãos de porta mesmo nas salas menores.
//
// As portas (InteractiveDoor) são IGNORADAS no bake, deixando o vão sempre navegável (o furo já
// existe na parede WallDoor). O agente do NavMesh não colide fisicamente com a porta fechada.
public class NavMeshRuntime : MonoBehaviour
{
    [Header("Agente (clearance do bake)")]
    public float raioAgente = 0.3f;     // pequeno para caber nos vãos de porta de salas menores
    public float alturaAgente = 1.5f;   // baixo o bastante para passar nas portas das salas menores
    public float degrauMax = 0.4f;
    public float inclinacaoMax = 45f;

    [Header("Camadas consideradas no bake")]
    public LayerMask camadas = ~0;      // tudo, por padrão

    private NavMeshData dadosNavMesh;
    private NavMeshDataInstance instancia;
    private readonly List<NavMeshBuildSource> fontes = new List<NavMeshBuildSource>();
    private readonly List<NavMeshBuildMarkup> marcacoes = new List<NavMeshBuildMarkup>();

    // Refaz o NavMesh cobrindo os limites informados (mundo).
    public void Rebake(Bounds limites)
    {
        // Margem para garantir que as bordas das salas entrem no volume
        limites.Expand(2f);

        NavMeshBuildSettings cfg = NavMesh.GetSettingsByID(0);
        cfg.agentRadius = raioAgente;
        cfg.agentHeight = alturaAgente;
        cfg.agentClimb = degrauMax;
        cfg.agentSlope = inclinacaoMax;

        // Ignora todas as portas no bake (mantém o vão sempre navegável)
        marcacoes.Clear();
        InteractiveDoor[] portas = FindObjectsByType<InteractiveDoor>(FindObjectsSortMode.None);
        foreach (InteractiveDoor p in portas)
        {
            marcacoes.Add(new NavMeshBuildMarkup { root = p.transform, ignoreFromBuild = true });
        }

        fontes.Clear();
        // Coleta de COLLIDERS (não de render meshes): não exige meshes com Read/Write e usa o
        // piso/paredes que já possuem colisores (o player anda neles).
        NavMeshBuilder.CollectSources(limites, camadas.value, NavMeshCollectGeometry.PhysicsColliders,
            0, marcacoes, fontes);

        if (dadosNavMesh == null)
        {
            dadosNavMesh = NavMeshBuilder.BuildNavMeshData(cfg, fontes, limites, Vector3.zero, Quaternion.identity);
            instancia = NavMesh.AddNavMeshData(dadosNavMesh);
        }
        else
        {
            NavMeshBuilder.UpdateNavMeshData(dadosNavMesh, cfg, fontes, limites);
        }
    }

    void OnDisable()
    {
        if (instancia.valid) instancia.Remove();
        dadosNavMesh = null;
    }
}
