using UnityEngine;
using UnityEngine.SceneManagement; // Caso queira resetar ou mudar de fase

public class GameManager : MonoBehaviour
{
    [Header("Configurações do Jogo")]
    public int totalPendrivesNecessarios = 3;
    private int pendrivesColetados = 0;

    [Header("Referências")]
    public GameObject portalVisual; // O objeto visual do portal (partículas, luzes, etc.)
    public Collider portalCollider; // O collider do portal

    void Start()
    {
        // O portal começa desativado
        if (portalVisual != null) portalVisual.SetActive(false);
        if (portalCollider != null) portalCollider.enabled = false;
    }

    // Função chamada quando o jogador pega um pendrive
    public void ColetarPendrive()
    {
        pendrivesColetados++;
        Debug.Log($"Pendrives coletados: {pendrivesColetados}/{totalPendrivesNecessarios}");

        if (pendrivesColetados >= totalPendrivesNecessarios)
        {
            AtivarPortal();
        }
    }

    void AtivarPortal()
    {
        Debug.Log("Todos os pendrives coletados! O portal macabro se abriu...");
        
        if (portalVisual != null) portalVisual.SetActive(true);
        if (portalCollider != null) portalCollider.enabled = true;
        
        // Aqui você pode adicionar um som bizarro de portal abrindo!
    }
}