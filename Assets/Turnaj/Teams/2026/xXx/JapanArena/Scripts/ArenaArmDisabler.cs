using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class ArenaArmDisabler : MonoBehaviour
{
    private sealed class DisabledArm
    {
        public float MotorForce;
        public float SpringForce;
        public float SpringDamper;
        public double Until;
    }

    private readonly Dictionary<HingeJoint, DisabledArm> disabledArms = new();

    public static void Apply(ArenaBonus pickup, RobotAgent robot, float duration)
    {
        var arm = robot.GetComponentInChildren<ArmComponent>();
        if (arm == null || !arm.TryGetComponent<HingeJoint>(out var joint))
            return;

        var controller = pickup.GetComponentInParent<ArenaArmDisabler>();
        if (controller == null)
            controller = pickup.gameObject.AddComponent<ArenaArmDisabler>();

        controller.Disable(joint, duration);
    }

    private void Disable(HingeJoint joint, float duration)
    {
        double until = Time.timeAsDouble + duration;
        if (disabledArms.TryGetValue(joint, out var current))
        {
            current.Until = System.Math.Max(current.Until, until);
            return;
        }

        var saved = new DisabledArm
        {
            MotorForce = joint.motor.force,
            SpringForce = joint.spring.spring,
            SpringDamper = joint.spring.damper,
            Until = until
        };
        disabledArms.Add(joint, saved);

        // Stock robot input can still toggle the drive flags. With zero force, the joint stays passive.
        SetDriveStrength(joint, 0f, 0f, 0f);
        StartCoroutine(RestoreAfterDelay(joint, saved));
    }

    private IEnumerator RestoreAfterDelay(HingeJoint joint, DisabledArm saved)
    {
        while (joint != null && Time.timeAsDouble < saved.Until)
            yield return null;

        Restore(joint, saved);
        disabledArms.Remove(joint);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        foreach (var entry in disabledArms)
            Restore(entry.Key, entry.Value);
        disabledArms.Clear();
    }

    private static void Restore(HingeJoint joint, DisabledArm saved)
    {
        if (joint != null)
            SetDriveStrength(joint, saved.MotorForce, saved.SpringForce, saved.SpringDamper);
    }

    private static void SetDriveStrength(HingeJoint joint, float motorForce, float springForce, float damper)
    {
        var motor = joint.motor;
        motor.force = motorForce;
        joint.motor = motor;

        var spring = joint.spring;
        spring.spring = springForce;
        spring.damper = damper;
        joint.spring = spring;
    }
}
