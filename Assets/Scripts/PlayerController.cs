using UnityEngine;

/// <summary>
/// 简单的玩家移动控制——WASD 移动 + 空格跳跃。
/// 挂到 Player GameObject 上。
/// </summary>
public class PlayerController : MonoBehaviour
{
    [Header("移动")]
    [Tooltip("移动速度（米/秒）")]
    public float moveSpeed = 5f;

    [Header("跳跃")]
    [Tooltip("跳跃力度")]
    public float jumpForce = 8f;

    private Rigidbody rb;
    private bool isGrounded;
    private bool jumpPressed;
    private Vector3 moveInput;

    void Start()
    {
        rb = GetComponent<Rigidbody>();

        // 锁死旋转，防止玩家摔倒
        if (rb != null)
            rb.constraints = RigidbodyConstraints.FreezeRotation;
    }

    void Update()
    {
        // 收集输入（Input 只能在 Update 中可靠读取）
        moveInput = new Vector3(Input.GetAxis("Horizontal"), 0f, Input.GetAxis("Vertical"));

        if (Input.GetKeyDown(KeyCode.Space) && isGrounded)
            jumpPressed = true;

        // Raycast 兜底检测——碰撞体在斜面滑动时可能误判离地
        if (!isGrounded)
        {
            if (Physics.Raycast(transform.position, Vector3.down, 1.2f))
                isGrounded = true;
        }
    }

    void FixedUpdate()
    {
        if (rb == null) return;

        // 移动——通过刚体速度，走物理引擎
        Vector3 vel = rb.linearVelocity;
        vel.x = moveInput.x * moveSpeed;
        vel.z = moveInput.z * moveSpeed;
        rb.linearVelocity = vel;

        // 跳跃——物理力，走 FixedUpdate 保证稳定性
        if (jumpPressed)
        {
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
            isGrounded = false;
            jumpPressed = false;
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Ground"))
            isGrounded = true;
    }

    void OnCollisionExit(Collision collision)
    {
        if (collision.gameObject.CompareTag("Ground"))
            isGrounded = false;
    }

    void OnCollisionStay(Collision collision)
    {
        // 确保接触时保持 grounded 状态
        if (collision.gameObject.CompareTag("Ground"))
            isGrounded = true;
    }
}
