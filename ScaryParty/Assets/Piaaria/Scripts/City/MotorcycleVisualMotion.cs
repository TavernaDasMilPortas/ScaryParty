using UnityEngine;

namespace ScaryParty.City
{
    public sealed class MotorcycleVisualMotion : MonoBehaviour
    {
        public Transform frontWheel, rearWheel, steering;
        public Vector3 frontAxis = Vector3.right, rearAxis = Vector3.right, steeringAxis = Vector3.up;
        [Min(0.01f)] public float frontRadius = .32f, rearRadius = .32f;
        public float maxSteeringAngle = 30f;
        Quaternion frontRest, rearRest, steerRest;
        Vector3 lastPosition;
        Quaternion lastRotation;
        float frontAngle, rearAngle, steerAngle;
        Transform bike;

        void OnEnable()
        {
            var controller = GetComponentInParent<DeliveryMotorcycleController>();
            bike = controller != null ? controller.transform : transform.parent;
            if (bike == null) bike = transform;
            lastPosition = bike.position;
            lastRotation = bike.rotation;
            if (frontWheel) frontRest = frontWheel.localRotation;
            if (rearWheel) rearRest = rearWheel.localRotation;
            if (steering) steerRest = steering.localRotation;
            frontAngle = rearAngle = steerAngle = 0f;
        }
        void LateUpdate()
        {
            if (!bike) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 delta = bike.position - lastPosition;
            float yaw = Mathf.DeltaAngle(lastRotation.eulerAngles.y, bike.eulerAngles.y);
            lastPosition = bike.position;
            lastRotation = bike.rotation;
            if (delta.magnitude > 3f) return; // recovery/teleport
            float distance = Vector3.Dot(delta, bike.forward);
            frontAngle = Mathf.Repeat(frontAngle + distance / Mathf.Max(.01f, frontRadius) * Mathf.Rad2Deg, 360f);
            rearAngle = Mathf.Repeat(rearAngle + distance / Mathf.Max(.01f, rearRadius) * Mathf.Rad2Deg, 360f);
            float desired = Mathf.Abs(distance) > .0001f ? Mathf.Clamp(yaw / dt * .4f * Mathf.Sign(distance), -maxSteeringAngle, maxSteeringAngle) : 0f;
            steerAngle = Mathf.Lerp(steerAngle, desired, 1f - Mathf.Exp(-12f * dt));
            if (steering) steering.localRotation = steerRest * Quaternion.AngleAxis(steerAngle, steeringAxis);
            if (frontWheel && frontWheel != steering) frontWheel.localRotation = frontRest * Quaternion.AngleAxis(frontAngle, frontAxis);
            if (rearWheel && rearWheel != steering) rearWheel.localRotation = rearRest * Quaternion.AngleAxis(rearAngle, rearAxis);
        }
        void OnDisable()
        {
            if (steering) steering.localRotation = steerRest;
            if (frontWheel && frontWheel != steering) frontWheel.localRotation = frontRest;
            if (rearWheel && rearWheel != steering) rearWheel.localRotation = rearRest;
        }
    }
}
