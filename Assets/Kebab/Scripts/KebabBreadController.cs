using System;
using UnityEngine;
using UnityEngine.Events;

namespace Brasa
{
    /// <summary>The two states of one kebab bread.</summary>
    public enum KebabBreadState
    {
        /// <summary>Opened flat bread on the preparation surface: ingredients are added on top.</summary>
        Flat,
        /// <summary>Finished kebab, rolled: the product the player picks up and serves.</summary>
        Rolled
    }

    /// <summary>
    /// One kebab bread with two models (Tools/Blender/build_kebab_bread.py): the flat bread and the rolled kebab.
    /// Only one is visible at a time; the colliders and the Rigidbody follow the active state.
    ///
    /// The state never changes by itself. The future preparation system calls <see cref="SetRolledState"/>
    /// when the player finishes assembling the kebab, so the rolled bread never appears while ingredients are
    /// still being added.
    ///
    /// Hierarchy (built by BRASA/13):
    ///   KebabBread_*        this component + Rigidbody. The pivot is the base of the flat bread in the Flat state
    ///    │                   and the centre of the kebab in the Rolled state (the object is moved when it switches).
    ///    ├ Flat             flat model + convex MeshCollider
    ///    │  └ IngredientSurface   top centre of the bread: parent ingredient pieces here, they hide when rolled
    ///    └ Rolled           rolled model + CapsuleCollider along Z
    ///       └ GripPoint     where a hand holds it; +Z points to the open end (OpenXR grip forward)
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KebabBreadController : MonoBehaviour
    {
        [Tooltip("State applied when the object wakes up. KebabBread_Flat starts Flat, KebabBread_Rolled starts Rolled.")]
        public KebabBreadState initialState = KebabBreadState.Flat;

        [Header("Flat: bread opened on the preparation surface")]
        public GameObject flatModel;
        public Collider flatCollider;
        [Tooltip("Top centre of the flat bread. Ingredient pieces parented here hide with the flat model when the kebab is rolled.")]
        public Transform ingredientSurface;
        [Tooltip("Usable radius of the top surface for ingredients (metres).")]
        public float surfaceRadius = 0.12f;
        [Tooltip("The flat bread stays still on the counter while ingredients are added (no physics simulation).")]
        public bool kinematicWhenFlat = true;

        [Header("Rolled: finished kebab")]
        public GameObject rolledModel;
        public Collider rolledCollider;
        [Tooltip("Grip pose for VR hands: centre of the kebab, +Z towards the open end, +Y up.")]
        public Transform gripPoint;
        [Tooltip("Height of the kebab's centre above the surface it lies on. Used to keep the bread on the counter when it switches state.")]
        public float rolledRestHeight = 0.028f;

        [Header("Physics")]
        public Rigidbody body;
        [Tooltip("Move the object up/down on a state change so the bread keeps resting on the same surface.")]
        public bool keepOnSurface = true;

        [Header("Events")]
        [Tooltip("Called after every state change with true when the kebab is now rolled.")]
        public UnityEvent<bool> onRolledChanged = new();

        /// <summary>Raised after every state change.</summary>
        public event Action<KebabBreadController, KebabBreadState> StateChanged;

        KebabBreadState state;
        bool applied;

        public KebabBreadState State => applied ? state : initialState;
        public bool IsRolled => State == KebabBreadState.Rolled;
        /// <summary>Ingredients can be placed only on the open, flat bread.</summary>
        public bool CanReceiveIngredients => State == KebabBreadState.Flat;
        /// <summary>A VR grab system should only pick up the finished, rolled kebab.</summary>
        public bool IsGrabbable => State == KebabBreadState.Rolled;
        /// <summary>Collider of the visible model (the one a hand or an ingredient touches).</summary>
        public Collider ActiveCollider => IsRolled ? rolledCollider : flatCollider;
        /// <summary>Attach pose for a hand: the grip point when rolled, the object itself otherwise.</summary>
        public Transform AttachPoint => IsRolled && gripPoint ? gripPoint : transform;

        void Awake() => ApplyInitialState();

        /// <summary>Shows the model of <see cref="initialState"/> without moving the object or raising events.</summary>
        public void ApplyInitialState()
        {
            if (!body) body = GetComponent<Rigidbody>();
            Apply(initialState, false, false);
        }

        /// <summary>true: hide the flat bread and show the finished, grabbable kebab. false: back to the flat bread.</summary>
        public void SetRolledState(bool rolled) => SetState(rolled ? KebabBreadState.Rolled : KebabBreadState.Flat);

        public void SetState(KebabBreadState newState)
        {
            if (applied && newState == state) return;
            if (!body) body = GetComponent<Rigidbody>();
            Apply(newState, applied && keepOnSurface, true);
        }

        public void ToggleState() => SetRolledState(!IsRolled);

        void Apply(KebabBreadState newState, bool moveOnSurface, bool notify)
        {
            bool rolled = newState == KebabBreadState.Rolled;

            if (moveOnSurface)
            {
                if (rolled)
                {
                    // The kebab lies on the spot where the flat bread was.
                    transform.position += Vector3.up * rolledRestHeight;
                }
                else
                {
                    // Back to an upright, horizontal bread under the kebab (keeps the heading).
                    Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                    if (forward.sqrMagnitude < 1e-6f) forward = Vector3.ProjectOnPlane(transform.up, Vector3.up);
                    transform.SetPositionAndRotation(transform.position - Vector3.up * rolledRestHeight,
                        forward.sqrMagnitude < 1e-6f ? Quaternion.identity : Quaternion.LookRotation(forward, Vector3.up));
                }
            }

            if (flatModel) flatModel.SetActive(!rolled);
            if (rolledModel) rolledModel.SetActive(rolled);
            if (flatCollider) flatCollider.enabled = !rolled;
            if (rolledCollider) rolledCollider.enabled = rolled;

            if (body)
            {
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.isKinematic = !rolled && kinematicWhenFlat;
                body.useGravity = true;
                if (!body.isKinematic) body.WakeUp();
            }

            state = newState;
            applied = true;
            if (!notify) return;
            StateChanged?.Invoke(this, newState);
            onRolledChanged?.Invoke(rolled);
        }

        /// <summary>
        /// World-space point on the top of the flat bread. u and v go from -1 to 1 across the surface (a disc);
        /// a margin keeps the point away from the edge. Useful to drop ingredient pieces on the bread.
        /// </summary>
        public Vector3 SurfacePoint(float u, float v, float margin = 0.015f)
        {
            Transform origin = ingredientSurface ? ingredientSurface : transform;
            var p = new Vector2(Mathf.Clamp(u, -1f, 1f), Mathf.Clamp(v, -1f, 1f));
            if (p.sqrMagnitude > 1f) p.Normalize();
            p *= Mathf.Max(0f, surfaceRadius - margin);
            return origin.TransformPoint(new Vector3(p.x, 0f, p.y));
        }

        /// <summary>True if a world-space point is above the usable top surface of the flat bread (within maxHeight).</summary>
        public bool IsOverSurface(Vector3 worldPoint, float maxHeight = 0.1f)
        {
            if (IsRolled) return false;
            Transform origin = ingredientSurface ? ingredientSurface : transform;
            Vector3 local = origin.InverseTransformPoint(worldPoint);
            return local.y >= -0.005f && local.y <= maxHeight && new Vector2(local.x, local.z).magnitude <= surfaceRadius;
        }

        [ContextMenu("Enrotllar (Rolled)")] void ContextRoll() => SetRolledState(true);
        [ContextMenu("Obrir (Flat)")] void ContextFlat() => SetRolledState(false);

        void OnDrawGizmosSelected()
        {
            if (State == KebabBreadState.Flat && ingredientSurface)
            {
                Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.9f);
                Gizmos.matrix = ingredientSurface.localToWorldMatrix;
                const int n = 24;
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2f / n, b = (i + 1) * Mathf.PI * 2f / n;
                    Gizmos.DrawLine(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * surfaceRadius, new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * surfaceRadius);
                }
            }
            if (State == KebabBreadState.Rolled && gripPoint)
            {
                Gizmos.matrix = gripPoint.localToWorldMatrix;
                Gizmos.color = Color.blue; Gizmos.DrawLine(Vector3.zero, Vector3.forward * 0.06f);
                Gizmos.color = Color.green; Gizmos.DrawLine(Vector3.zero, Vector3.up * 0.04f);
            }
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
