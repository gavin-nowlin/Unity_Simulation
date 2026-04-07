using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Geometry;

public class JimmyRoverController : MonoBehaviour
{
    [Header("Wheels")]
    public ArticulationBody frontLeftWheel;
    public ArticulationBody frontRightWheel;
    public ArticulationBody rearLeftWheel;
    public ArticulationBody rearRightWheel;
    
    [Header("Rover Configuration")]
    public float wheelBase = 0.5f;  // Distance between left and right wheels (meters)
    public float wheelRadius = 0.1f;  // Wheel radius (meters)
    
    [Header("Drive Settings")]
    public float maxForce = 100f;  // Maximum force for the wheel drives
    public float damping = 10f;  // Damping for the wheel drives
    
    private ROSConnection ros;
    
    void Start()
    {
        // Configure articulation drives for velocity control
        ConfigureWheelDrive(frontLeftWheel);
        ConfigureWheelDrive(frontRightWheel);
        ConfigureWheelDrive(rearLeftWheel);
        ConfigureWheelDrive(rearRightWheel);
        
        // Get ROS connection instance
        ros = ROSConnection.GetOrCreateInstance();
        
        // Subscribe to cmd_vel topic
        ros.Subscribe<TwistMsg>("/cmd_vel", ReceiveTwist);
        
        Debug.Log("Jimmy Rover Controller: Subscribed to /cmd_vel");
    }

    // void Update() {
    //     // If no messages received recently, send zero velocity
    //     if (ros != null && ros.LastMessageTime > 1.0f)  // No messages for 1 second
    //         SetAllWheelsVelocity(0f);
    // }

    void ConfigureWheelDrive(ArticulationBody wheel)
    {
        if (wheel == null) return;
        
        // Get the current drive configuration
        ArticulationDrive drive = wheel.xDrive;
        
        // Configure for velocity control
        drive.stiffness = 0;  // Set to 0 for pure velocity control
        drive.damping = damping;
        drive.forceLimit = maxForce;
        drive.targetVelocity = 0;
        
        // Apply the drive configuration
        wheel.xDrive = drive;
        
        // Increase max angular velocity to allow faster wheel rotation
        wheel.maxAngularVelocity = 100f;  // rad/s
    }
    
    void ReceiveTwist(TwistMsg twistMsg)
    {
        // Extract linear and angular velocities
        float linearVelocity = -(float)twistMsg.linear.x;  // Forward/backward (m/s)
        float angularVelocity = (float)twistMsg.angular.z;  // Rotation (rad/s)
        
        // Calculate individual wheel velocities using differential drive equations
        // v_left = v - (omega * wheelBase / 2)
        // v_right = v + (omega * wheelBase / 2)
        float leftVelocity = linearVelocity - (angularVelocity * wheelBase / 2.0f);
        float rightVelocity = linearVelocity + (angularVelocity * wheelBase / 2.0f);
        
        // Convert linear velocities to angular velocities (rad/s)
        float leftAngularVel = leftVelocity / wheelRadius;
        float rightAngularVel = rightVelocity / wheelRadius;
        
        // Convert to degrees per second (Unity uses degrees for ArticulationDrive)
        float leftTargetVelocity = leftAngularVel * Mathf.Rad2Deg;
        float rightTargetVelocity = rightAngularVel * Mathf.Rad2Deg;
        
        // Set wheel velocities
        SetWheelVelocity(frontLeftWheel, leftTargetVelocity);
        SetWheelVelocity(rearLeftWheel, leftTargetVelocity);
        SetWheelVelocity(frontRightWheel, rightTargetVelocity);
        SetWheelVelocity(rearRightWheel, rightTargetVelocity);
        
        Debug.Log($"Twist received - Linear: {linearVelocity:F2} m/s, Angular: {angularVelocity:F2} rad/s | Left: {leftTargetVelocity:F1}°/s, Right: {rightTargetVelocity:F1}°/s");
    }
    
    void SetWheelVelocity(ArticulationBody wheel, float targetVelocity)
    {
        if (wheel == null) return;
        
        // Get the current drive
        ArticulationDrive drive = wheel.xDrive;
        
        // Set the target velocity
        drive.targetVelocity = targetVelocity;
        
        // Apply the updated drive
        wheel.xDrive = drive;
    }
}
