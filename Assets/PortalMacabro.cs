using UnityEngine;
using UnityEngine.SceneManagement;

public class PortalMacabro : MonoBehaviour
{
    [SerializeField] private string nomeDaProximaCena = "Vitoria";

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            Debug.Log("Você escapou das Backrooms!");
            
           
        }
    }
}