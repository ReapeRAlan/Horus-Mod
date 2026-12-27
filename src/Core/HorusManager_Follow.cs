using System.Collections.Generic;
using HorusMod.Interaction;
using HorusMod.UI;
using UnityEngine;

namespace HorusMod.Core
{
    public partial class HorusManager
    {
        private readonly List<Unit> followTargets = new List<Unit>();
        private float followDistance;
        private float followHeading;
        private bool followingAircraft;
        internal bool Following => followTargets.Count != 0;

        private void StopFollowing()
        {
            if (Following && CameraStateManager.i != null)
            {
                // If an obstruction lifted the camera, resume from the visible angle.
                Vector3 pose = CameraStateManager.i.transform.eulerAngles;
                rotationX = pose.y;
                rotationY = Mathf.DeltaAngle(0f, pose.x);
            }
            followTargets.Clear();
            followingAircraft = false;
        }

        private bool SameTargets()
        {
            if (!Following || worldSelection.Count != followTargets.Count) return false;
            for (int i = 0; i < followTargets.Count; i++)
            {
                Unit unit = followTargets[i];
                if (unit == null || unit.disabled || unit.unitState == Unit.UnitState.Destroyed ||
                    unit != worldSelection.Units[i]) return false;
            }
            return true;
        }

        public void FocusSelection()
        {
            if (!horusActive || AtHelm || worldSelection == null || CameraStateManager.i == null) return;
            if (SameTargets())
            {
                StopFollowing();
                HorusToasts.Show("Free camera", gameMessage: false);
                return;
            }
            StopFollowing();
            worldSelection.Purge();
            if (!worldSelection.HasSelection) { HorusToasts.Show("Select a unit to follow."); return; }
            if (HasPlacement) CancelPlacement();
            followTargets.AddRange(worldSelection.Units);
            Unit first = followTargets[0];
            followingAircraft = followTargets.Count == 1 && first is Aircraft;
            followDistance = 50f;
            foreach (Unit unit in followTargets)
                if (unit.definition != null)
                    followDistance = Mathf.Max(followDistance, Mathf.Max(unit.definition.length, unit.definition.width) * 2.5f);
            followHeading = first.transform.eulerAngles.y;
            Vector3 euler = CameraStateManager.i.transform.eulerAngles;
            rotationX = followingAircraft ? followHeading : euler.y;
            rotationY = followingAircraft ? 14f : Mathf.Clamp(Mathf.DeltaAngle(0f, euler.x), 22f, 88f);
            flight.Stop();
            if (!DynamicMap.mapMaximized) TrackSelection();
            if (Following) HorusToasts.Show("Following   /   RMB orbit   /   Wheel zoom   /   F release", gameMessage: false);
        }

        private void LateUpdate()
        {
            if (AtHelm) { LateDriveCamera(); return; }
            if (!Following) return;
            if (!horusActive || AtHelm || CameraStateManager.i == null || !SameTargets() || HasPlacement)
            {
                StopFollowing();
                return;
            }
            if (DynamicMap.mapMaximized) return;
            if (hideGUI && Application.isFocused && Input.GetKeyDown(KeyCode.F)) { StopFollowing(); return; }
            TrackSelection();
        }

        private void TrackSelection()
        {
            // Positions are sampled after movement every frame in the current floating
            // origin. Do not smooth absolute positions, which lag behind fast jets.
            Vector3 target = Vector3.zero;
            foreach (Unit unit in followTargets) target += unit.transform.position;
            target /= followTargets.Count;
            float spread = 0f, minimum = 16f;
            foreach (Unit unit in followTargets)
            {
                spread = Mathf.Max(spread, Vector3.Distance(target, unit.transform.position));
                if (unit.definition != null)
                    minimum = Mathf.Max(minimum, Mathf.Max(unit.definition.length, unit.definition.width) * 1.1f);
            }
            if (followingAircraft)
            {
                Vector3 forward = followTargets[0].transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude > 0.04f)
                {
                    float current = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                    float change = Mathf.DeltaAngle(followHeading, current) *
                        FocusViewPolicy.HeadingResponse(Time.unscaledDeltaTime);
                    followHeading += change;
                    rotationX += change;
                }
            }
            float distance = Mathf.Max(followDistance, minimum + 2.4f * spread);
            float sea = new GlobalPosition(0f, 0f, 0f).ToLocalPosition().y;
            // A group centre can be buried inside a hill between two units.
            if (TrySampleGroundHeight(target, out float surface)) target.y = Mathf.Max(target.y, surface);
            target.y = Mathf.Max(target.y, sea) + 1.5f;
            rotationY = Mathf.Clamp(rotationY, followingAircraft ? -55f : 22f, 88f);
            // Preserve the requested orbit when temporarily lifted over a ridge.
            float pitch = rotationY;
            // At most ten 15 degree steps between the lowest orbit and overhead.
            for (int attempt = 0; attempt <= 10 && !float.IsNaN(pitch) && !float.IsNaN(rotationX); attempt++)
            {
                Quaternion view = Quaternion.Euler(pitch, rotationX, 0f);
                Vector3 eye = target - view * Vector3.forward * distance;
                float floor = TrySampleGroundHeight(eye, out float ground) ? Mathf.Max(ground, sea) : sea;
                if (FocusViewPolicy.ClearsSurface(eye.y, floor) &&
                    !Physics.Linecast(eye, target, 1 << 6, QueryTriggerInteraction.Ignore))
                {
                    CameraStateManager.i.transform.SetPositionAndRotation(eye, view);
                    return;
                }
                if (pitch >= 88f) break;
                pitch = Mathf.Min(88f, pitch + 15f);
            }
            StopFollowing();
            HorusToasts.Show("Follow stopped: terrain blocks the view.");
        }
    }
}
