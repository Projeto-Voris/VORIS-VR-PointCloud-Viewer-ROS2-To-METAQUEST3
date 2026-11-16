using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.ROSGeometry;
// IMPORTANTE: Mudança para PoseWithCovarianceStampedMsg
using PoseWithCovarianceStampedMsg = RosMessageTypes.Geometry.PoseWithCovarianceStampedMsg;

public class OdomReceiver : MonoBehaviour
{
    ROSConnection ros;
    public string topicName = "/Passive/slam/pose_cov";

    private Vector3 targetPosition;
    private Quaternion targetRotation;
    private bool hasNewData = false;
    private int messageCount = 0;

    void Start()
    {
        ros = ROSConnection.GetOrCreateInstance();
        // Inscrevendo no tipo correto
        ros.Subscribe<PoseWithCovarianceStampedMsg>(topicName, ReceivePose);
    }

    void ReceivePose(PoseWithCovarianceStampedMsg msg)
    {
        // Precisamos acessar msg.pose.pose porque a covariância adiciona uma camada extra
        targetPosition = msg.pose.pose.position.From<FLU>();
        targetRotation = msg.pose.pose.orientation.From<FLU>();

        messageCount++;
        hasNewData = true;
    }

    void Update()
    {
        if (!hasNewData) return;

        transform.localPosition = targetPosition;
        transform.localRotation = targetRotation;

        Debug.Log($"[Msg #{messageCount}] Pose Covariante aplicada.");

        hasNewData = false;
    }
}