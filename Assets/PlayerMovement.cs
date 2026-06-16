using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [Header("Configurações de Movimento")]
    public CharacterController controller;
    public float speed = 5f;
    public float crouchSpeed = 2.5f;
    public float gravity = -19.62f;
    public float jumpHeight = 1.2f;

    [Header("Agachamento")]
    public float crouchHeight = 1.2f;
    float standingHeight;
    float standingCenterY;

    [Header("Animação")]
    public Animator animator;

    Vector3 velocity;
    bool isGrounded;
    bool isCrouching;

    void Start()
    {
        // Reduz o tamanho do personagem para ficar proporcional ao cenário
        transform.localScale = new Vector3(0.8f, 0.8f, 0.8f);

        standingHeight = controller.height;
        standingCenterY = controller.center.y;
        if (controller != null)
        {
            controller.radius = 0.22f; // Reduz o raio para passar pelas portas sem travar
        }
    }

    void Update()
    {
        // 1. Verificação de Chão
        isGrounded = controller.isGrounded;

        if (isGrounded && velocity.y < 0)
        {
            velocity.y = -2f;
        }

        // 2. Inputs de Movimento (WASD / Setas)
        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");

        // 3. Agachamento (Left Ctrl) — segura para agachar
        isCrouching = Input.GetKey(KeyCode.LeftControl);
        animator.SetBool("isCrouching", isCrouching);

        // 4. Ajusta a hitbox do CharacterController ao agachar/levantar
        float targetHeight = isCrouching ? crouchHeight : standingHeight;
        controller.height = Mathf.Lerp(controller.height, targetHeight, Time.deltaTime * 10f);
        controller.center = new Vector3(0f, controller.height / 2f, 0f);

        // 5. Lógica de Movimento (mais lento agachado)
        float currentSpeed = isCrouching ? crouchSpeed : speed;
        Vector3 move = transform.right * x + transform.forward * z;
        controller.Move(move * currentSpeed * Time.deltaTime);

        // 6. Pulo (Space) — só no chão e sem estar agachado
        if (Input.GetButtonDown("Jump") && isGrounded && !isCrouching)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            animator.SetTrigger("jump");
        }

        // 7. Animação de andar
        animator.SetBool("isWalking", x != 0 || z != 0);

        // 8. Gravidade
        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);
    }
}