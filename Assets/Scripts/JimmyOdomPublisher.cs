// JimmyOdomPublisher.cs
// Requires: com.unity.robotics.ros-tcp-connector (Unity Robotics Hub)
//           ROS2 mode set in Robotics → ROS Settings
using System;
using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using RosMessageTypes.Nav;
using RosMessageTypes.BuiltinInterfaces;

public class JimmyOdomPublisher : MonoBehaviour
{
    [Header("ROS")]
    public string odomTopic    = "/odom";
    public string odomFrame    = "odom";
    public string baseFrame    = "base_link";
    public float  publishRateHz = 20f;

    ROSConnection _ros;
    float _interval, _timer;

    // For velocity estimation
    Vector3 _lastPos;
    float   _lastYaw, _lastTime;

    void Start()
    {
        _ros = ROSConnection.GetOrCreateInstance();
        _ros.RegisterPublisher<OdometryMsg>(odomTopic);

        _interval = 1f / publishRateHz;
        _lastPos  = transform.position;
        _lastYaw  = transform.eulerAngles.y;
        _lastTime = Time.time;
    }

    void Update()
    {
        _timer += Time.deltaTime;
        if (_timer >= _interval) { _timer -= _interval; Publish(); }
    }

    void Publish()
    {
        float now = Time.time;
        float dt  = now - _lastTime;
        if (dt <= 0f) return;

        Vector3    pos = transform.position;
        Quaternion rot = transform.rotation;

        // Linear velocity — project world delta onto robot's forward axis
        float linearX = Vector3.Dot((pos - _lastPos) / dt, transform.forward);

        // Angular velocity — Unity Y-axis yaw, negated to match ROS CCW convention
        float yaw    = transform.eulerAngles.y;
        float angZ   = -Mathf.DeltaAngle(_lastYaw, yaw) * Mathf.Deg2Rad / dt;

        var odom = new OdometryMsg();
        odom.header.stamp    = new TimeMsg((int)Math.Floor(now),
                                           (uint)((now % 1f) * 1e9));
        odom.header.frame_id = odomFrame;
        odom.child_frame_id  = baseFrame;

        // To<FLU>() converts Unity left-hand (X right, Y up, Z fwd)
        //           → ROS right-hand  (X fwd,   Y left, Z up)
        odom.pose.pose.position    = pos.To<FLU>();
        odom.pose.pose.orientation = rot.To<FLU>();
        odom.twist.twist.linear.x  = linearX;
        odom.twist.twist.angular.z = angZ;

        _ros.Publish(odomTopic, odom);

        _lastPos  = pos;
        _lastYaw  = yaw;
        _lastTime = now;

        // DEBUG
        Debug.Log("pos: " + pos + ", yaw: " + yaw);
        Debug.Log($"Unity euler: {transform.eulerAngles}, " +
                $"ROS quat: {rot.To<FLU>().x:F3}, {rot.To<FLU>().y:F3}, " +
                $"z: {rot.To<FLU>().z:F3}, w: {rot.To<FLU>().w:F3}");

    }
}
