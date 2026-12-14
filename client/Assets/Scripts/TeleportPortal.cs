using UnityEngine;

/// <summary>
/// 折跃门（传送门）组件。
/// 玩家（或主相机）走进触发器后，被平移到目标房间的落点。
/// 两个房间位于同一场景，直接修改 Transform 即可，无需跨场景加载。
/// </summary>
public class TeleportPortal : MonoBehaviour
{
    [Header("传送目标点（对面房间的落点）")]
    [Tooltip("拖入对面房间里的一个空物体（Transform），传送后玩家会出现在它的位置。")]
    public Transform targetPoint;

    [Header("落地朝向")]
    [Tooltip("是否覆盖玩家落地后的朝向。")]
    public bool overrideRotation = true;

    [Tooltip("落地后朝向的世界方向（例如面向房间中心）。")]
    public Vector3 targetForward = Vector3.forward;

    [Header("防抖")]
    [Tooltip("两次传送之间的最短间隔（秒），防止两扇门挨得太近导致来回弹跳。")]
    public float cooldown = 0.6f;

    [Header("玩家识别")]
    [Tooltip("勾选后也接受 Main Camera 作为传送对象（在还没挂玩家控制器时使用）。")]
    public bool acceptMainCamera = true;

    private float _lastTeleportTime = -999f;

    private void OnTriggerEnter(Collider other)
    {
        if (targetPoint == null)
            return;

        if (!IsTeleportTarget(other))
            return;

        // 冷却判断
        if (Time.time - _lastTeleportTime < cooldown)
            return;

        Teleport(other.transform);
    }

    private bool IsTeleportTarget(Collider other)
    {
        // 优先：带 Player 标签或 CharacterController 的玩家
        if (other.CompareTag("Player"))
            return true;

        if (other.GetComponent<CharacterController>() != null)
            return true;

        if (other.GetComponent<Rigidbody>() != null && other.GetComponent<Camera>() == null)
            return true;

        // 回退：主相机（还没挂移动脚本时）
        if (acceptMainCamera)
        {
            var cam = other.GetComponentInParent<Camera>();
            if (cam != null)
                return true;
        }

        return false;
    }

    private void Teleport(Transform subject)
    {
        _lastTeleportTime = Time.time;

        // 目标位置
        Vector3 pos = targetPoint.position;
        subject.position = pos;

        // 可选：覆盖朝向
        if (overrideRotation && targetForward.sqrMagnitude > 0.0001f)
        {
            subject.rotation = Quaternion.LookRotation(targetForward, Vector3.up);
        }

        // 若带 CharacterController，同步其位置，避免下一帧物理把它拉回
        var cc = subject.GetComponent<CharacterController>();
        if (cc != null)
        {
            bool wasEnabled = cc.enabled;
            cc.enabled = false;
            cc.transform.position = pos;
            cc.enabled = wasEnabled;
        }
    }

    private void OnDrawGizmos()
    {
        if (targetPoint == null)
            return;

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position, targetPoint.position);
        Gizmos.DrawWireSphere(targetPoint.position, 0.25f);
    }
}
