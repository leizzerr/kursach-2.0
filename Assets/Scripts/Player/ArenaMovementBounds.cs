using EvaVr.Combat;
using UnityEngine;
namespace EvaVr.Player
{
    /// <summary>Keep the mech on the fighting plaza or its access road.</summary>
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ArenaMovementBounds : MonoBehaviour
    {
        // The curb starts at the edge of the 61-unit plaza. Leave a small inset.
        internal const float PlazaLimit = 30.3f;
        internal const float RoadHalfWidth = 1.2f;
        private const float RoadOverlap = 0.5f;
        private const float RoadEndZ = ArenaPresentation.AlleyEndZ + .75f;
        private Rigidbody body;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
        }

        private Vector3 Constrain(Vector3 p)
        {
            Vector3 plaza = new Vector3(Mathf.Clamp(p.x, -PlazaLimit, PlazaLimit), p.y, Mathf.Clamp(p.z, -PlazaLimit, PlazaLimit));
            Vector3 road = new Vector3(Mathf.Clamp(p.x, -RoadHalfWidth, RoadHalfWidth), p.y, Mathf.Clamp(p.z, RoadEndZ, -PlazaLimit + RoadOverlap));
            return (p - plaza).sqrMagnitude <= (p - road).sqrMagnitude ? plaza : road;
        }
        private void FixedUpdate()
        {
            Vector3 p = Constrain(body.position);
            body.position = p;
            body.linearVelocity = (Constrain(p + body.linearVelocity * Time.fixedDeltaTime) - p) / Time.fixedDeltaTime;
        }
    }
}
