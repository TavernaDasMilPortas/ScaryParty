using UnityEngine;
namespace ScaryParty.City.Structures
{
    // State is replicated by a registered CityDynamicPropNetwork proxy.
    // This component never sends ownership requests or client-authored impulses.
    public sealed class CityDynamicProp : MonoBehaviour
    {
        public string stableId;
        [System.NonSerialized] public bool simulationAllowed;
        public float mass = 10;
        Rigidbody body;
        Vector3 spawnPosition;
        Quaternion spawnRotation;
        Vector3 targetPosition;
        Quaternion targetRotation;
        bool client;
        public void Initialize(bool remote)
        {
            client = remote; spawnPosition = targetPosition = transform.position; spawnRotation = targetRotation = transform.rotation;
            body = GetComponent<Rigidbody>();
            if (body == null) body = gameObject.AddComponent<Rigidbody>();
            body.mass = Mathf.Max(.1f, mass); body.isKinematic = remote;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = remote ? CollisionDetectionMode.Discrete : CollisionDetectionMode.ContinuousDynamic;
        }
        public void Apply(Vector3 pos, Quaternion rot) { targetPosition = pos; targetRotation = rot; }
        void FixedUpdate()
        {
            if (body == null) return;
            if (client) { body.MovePosition(Vector3.Lerp(body.position, targetPosition, .5f)); body.MoveRotation(Quaternion.Slerp(body.rotation, targetRotation, .5f)); }
            else if (body.position.y < spawnPosition.y - 20) { body.position = spawnPosition; body.rotation = spawnRotation; body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        }
    }
}
