using UnityEngine;

public class PendriveItem : MonoBehaviour
{
    private GameManager gameManager;

    void Start()
    {
        // Encontra o GameManager automaticamente na cena
        gameManager = Object.FindFirstObjectByType<GameManager>(); // Método moderno da Unity 6
        
        if (gameManager == null)
        {
            Debug.LogError("GameManager não encontrado na cena!");
        }
    }

    void Update()
    {
        // Efeito visual opcional: faz o pendrive girar e flutuar no cenário macabro
        transform.Rotate(Vector3.up * 50 * Time.deltaTime, Space.World);
    }

    private void OnTriggerEnter(Collider other)
    {
        // Verifica se quem tocou no pendrive foi o Jogador (ajuste a Tag se necessário)
        if (other.CompareTag("Player"))
        {
            if (gameManager != null)
            {
                gameManager.ColetarPendrive();
            }

            // Destrói o pendrive da cena
            Destroy(gameObject);
        }
    }
}