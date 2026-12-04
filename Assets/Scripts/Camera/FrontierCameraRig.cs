using Unity.Cinemachine;
using UnityEngine;

namespace ProjectFrontier
{
    /// <summary>
    /// Drives the Cinemachine 3 2D camera rig target:
    /// - On Title (Ready): slow 2D parallax pan (~0.5 units/s) across the live village.
    /// - In Gameplay: tracks the player smoothly within village bounds.
    /// </summary>
    public class FrontierCameraRig : MonoBehaviour
    {
        public Transform playerTarget;
        public Transform cameraAnchor;
        public CinemachineCamera virtualCamera;

        [Header("2D Title Pan")]
        public float titlePanSpeed = 0.5f;
        public float titlePanRadiusX = 2.0f;
        public float titlePanRadiusY = 0.8f;

        [Header("Gameplay Bounds")]
        public Vector2 clampMin = new Vector2(-16.0f, -2.2f);
        public Vector2 clampMax = new Vector2(4.2f, 2.2f);

        private float _panTime;
        private bool _hasBoundsOverride;
        private Vector2 _overrideMin, _overrideMax;

        public static FrontierCameraRig Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Gameplay follow bounds for another zone (#21: a ruins floor). Cleared with <see cref="ClearBoundsOverride"/>.</summary>
        public void SetBoundsOverride(Vector2 min, Vector2 max)
        {
            _hasBoundsOverride = true;
            _overrideMin = min;
            _overrideMax = max;
        }

        public void ClearBoundsOverride() => _hasBoundsOverride = false;

        /// <summary>Jumps the camera to the player with no smoothing or damping (after a teleport).</summary>
        public void SnapToTarget()
        {
            if (cameraAnchor == null || playerTarget == null) return;
            cameraAnchor.position = ClampedTarget(playerTarget.position);
            if (virtualCamera != null) virtualCamera.PreviousStateIsValid = false;
        }

        private Vector3 ClampedTarget(Vector3 p)
        {
            Vector2 min = _hasBoundsOverride ? _overrideMin : clampMin;
            Vector2 max = _hasBoundsOverride ? _overrideMax : clampMax;
            return new Vector3(Mathf.Clamp(p.x, min.x, max.x), Mathf.Clamp(p.y, min.y, max.y), 0f);
        }

        private void Awake()
        {
            Instance = this;
            if (cameraAnchor == null)
            {
                var anchorGo = new GameObject("CameraTargetAnchor");
                cameraAnchor = anchorGo.transform;
            }
            if (virtualCamera != null)
            {
                virtualCamera.Target.TrackingTarget = cameraAnchor;
            }
        }

        private void LateUpdate()
        {
            if (cameraAnchor == null) return;
            var loop = FrontierGameLoop.Instance;
            bool isTitle = loop == null || loop.State == RunState.Ready;

            if (isTitle)
            {
                if (FrontierGameLoop.AtMenuStage) return;   // menu stage (#208): the world is not drawn, so no title pan
                _panTime += Time.unscaledDeltaTime * titlePanSpeed;
                float x = Mathf.Sin(_panTime * 0.45f) * titlePanRadiusX;
                float y = Mathf.Cos(_panTime * 0.30f) * titlePanRadiusY;
                cameraAnchor.position = new Vector3(x, y, 0f);
            }
            else if (playerTarget != null)
            {
                cameraAnchor.position = Vector3.Lerp(cameraAnchor.position, ClampedTarget(playerTarget.position), 1f - Mathf.Exp(-10f * Time.deltaTime));
            }
        }
    }
}
