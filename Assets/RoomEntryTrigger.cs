using UnityEngine;

// Trigger leve colocado na emenda de cada sala gerada. Quando o jogador o atravessa,
// avisa o OfficeReplicator para gerar a próxima sala à frente e limpar as de trás.
public class RoomEntryTrigger : MonoBehaviour
{
    public OfficeReplicator manager;
    public int roomIndex;
    private bool fired;

    void OnTriggerEnter(Collider other)
    {
        if (fired) return;

        // Mesmo critério de detecção do player usado em InteractiveDoor/JumpscareTrigger
        bool isPlayer = other.GetComponentInParent<PlayerMovement>() != null
                        || other.CompareTag("Player");
        if (!isPlayer) return;

        fired = true;
        if (manager != null) manager.OnPlayerEnteredRoom(roomIndex);
    }
}
