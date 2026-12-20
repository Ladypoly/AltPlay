using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace QuestWater
{
    /// <summary>Stands on the sand: head tracking, left stick to walk, right stick to turn.</summary>
    public sealed class VisitorRig : MonoBehaviour
    {
        public QuestBeach beach;
        public Transform head;
        public Vector2 start = new(-2.5f, -0.6f);
        public float startYaw = 158f, speed = 1.6f;

        /// <summary>Holds the picture still whatever the headset does. For measuring with the headset on a table, not for wearing.</summary>
        [System.NonSerialized] public bool lockView;

        const float EyeHeight = 1.65f, LookDown = 14f;

        InputAction position, rotation, walk, turn;
        Vector2 place;
        float yaw;
        bool turned, floor;
        static readonly List<XRInputSubsystem> subsystems = new();

        void OnEnable()
        {
            position = Listen("<XRHMD>/centerEyePosition");
            rotation = Listen("<XRHMD>/centerEyeRotation");
            walk = Listen("<XRController>{LeftHand}/{Primary2DAxis}");
            turn = Listen("<XRController>{RightHand}/{Primary2DAxis}");
            place = start;
            yaw = startYaw;
            Application.onBeforeRender += Track;
        }

        void OnDisable()
        {
            Application.onBeforeRender -= Track;
            foreach (var a in new[] { position, rotation, walk, turn }) a?.Dispose();
        }

        static InputAction Listen(string binding)
        {
            var a = new InputAction(binding: binding);
            a.Enable();
            return a;
        }

        void Update()
        {
            if (!floor)
            {
                SubsystemManager.GetSubsystems(subsystems);
                foreach (var s in subsystems) floor |= s.running && s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
            }
            if (!lockView)
            {
                float t = turn.ReadValue<Vector2>().x;
                if (!turned && Mathf.Abs(t) > 0.7f) { yaw += 30 * Mathf.Sign(t); turned = true; }
                else if (Mathf.Abs(t) < 0.3f) turned = false;
                var w = walk.ReadValue<Vector2>();
                if (w.sqrMagnitude > 0.04f)
                {
                    var d = Quaternion.Euler(0, head.eulerAngles.y, 0) * new Vector3(w.x, 0, w.y) * (speed * Time.deltaTime);
                    place = Vector2.ClampMagnitude(place + new Vector2(d.x, d.z), 34);
                }
            }
            Track();
        }

        void Track()
        {
            bool tracked = position.controls.Count > 0;
            Vector3 p = tracked ? position.ReadValue<Vector3>() : new Vector3(0, EyeHeight, 0);
            Quaternion r = tracked ? rotation.ReadValue<Quaternion>() : Quaternion.Euler(LookDown, 0, 0);
            if (Quaternion.Dot(r, r) < 0.5f) r = Quaternion.identity;
            head.SetLocalPositionAndRotation(p, r);
            float ground = Mathf.Max(beach.GroundAt(place.x, place.y), -0.9f);
            if (lockView)
            {
                transform.rotation = Quaternion.Euler(LookDown, yaw, 0) * Quaternion.Inverse(r);
                transform.position = new Vector3(place.x, ground + EyeHeight, place.y) - transform.rotation * p;
            }
            else transform.SetPositionAndRotation(new Vector3(place.x, ground, place.y), Quaternion.Euler(0, yaw, 0));
        }
    }
}
