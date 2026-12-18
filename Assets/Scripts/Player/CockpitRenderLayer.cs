using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EvaVr.Player
{
    /// <summary>Draw the cockpit after the world with its own depth buffer.</summary>
    public class CockpitRenderLayer : MonoBehaviour
    {
        internal const int InteriorLayer = 30;
        private Camera _worldCamera, _interiorCamera;
        private UniversalAdditionalCameraData _baseData;
        private int _originalHiddenLayers;
        private bool _visible = true;
        private bool _projectedView;
        private bool _stereoWorld;
        private int _originalWorldMask;
        private CameraClearFlags _originalClear;
        private Color _originalBackground;

        public void Initialize(Camera worldCamera, bool useStereoWorld)
        {
            _worldCamera = worldCamera;
            _originalWorldMask = worldCamera.cullingMask;
            _originalClear = worldCamera.clearFlags;
            _originalBackground = worldCamera.backgroundColor;
            foreach (var child in GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = InteriorLayer;
            int cockpitHiddenLayers = (1 << InteriorLayer) | (1 << MechExterior.ExteriorLayer);
            _originalHiddenLayers = _worldCamera.cullingMask & cockpitHiddenLayers;
            if (useStereoWorld)
            {
                UseStereoWorld();
                return;
            }
            _worldCamera.cullingMask &= ~cockpitHiddenLayers;
            var go = new GameObject("Cockpit_OverlayCamera");
            go.transform.SetParent(_worldCamera.transform, false);
            _interiorCamera = go.AddComponent<Camera>();
            _interiorCamera.CopyFrom(_worldCamera);
            _interiorCamera.cullingMask = 1 << InteriorLayer;
            _interiorCamera.stereoTargetEye = StereoTargetEyeMask.None;
            _interiorCamera.clearFlags = CameraClearFlags.Depth;
            _interiorCamera.depth = _worldCamera.depth + 1;
            _interiorCamera.useOcclusionCulling = false;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
            {
                _baseData = _worldCamera.GetUniversalAdditionalCameraData();
                var overlayData = _interiorCamera.GetUniversalAdditionalCameraData();
                overlayData.renderType = CameraRenderType.Overlay;
                // URP 17.6 exposes clearDepth as read-only; a new overlay defaults to true.
                overlayData.renderPostProcessing = false;
                _baseData.cameraStack.Add(_interiorCamera);
            }
        }

        internal void UseStereoWorld()
        {
            _stereoWorld = true;
            if (_interiorCamera != null)
            {
                _interiorCamera.enabled = false;
                if (_baseData != null) _baseData.cameraStack.Remove(_interiorCamera);
            }
            _worldCamera.cullingMask = (_originalWorldMask | (1 << InteriorLayer)) & ~(1 << MechExterior.ExteriorLayer);
            _worldCamera.clearFlags = _originalClear;
            _worldCamera.backgroundColor = _originalBackground;
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_interiorCamera != null)
                _interiorCamera.enabled = visible && !_stereoWorld && !_projectedView && _worldCamera.enabled;
        }

        internal void SetProjectedView(bool active)
        {
            _projectedView = active;
            SetVisible(_visible);
        }

        private void LateUpdate()
        {
            if (_worldCamera == null || _interiorCamera == null || _stereoWorld || _projectedView) return;
            _interiorCamera.fieldOfView = _worldCamera.fieldOfView;
            _interiorCamera.nearClipPlane = _worldCamera.nearClipPlane;
            _interiorCamera.farClipPlane = _worldCamera.farClipPlane;
            _interiorCamera.rect = _worldCamera.rect;
            _interiorCamera.targetTexture = _worldCamera.targetTexture;
            _interiorCamera.enabled = _visible && _worldCamera.enabled;
        }

        private void OnDestroy()
        {
            if (_baseData != null && _interiorCamera != null)
                _baseData.cameraStack.Remove(_interiorCamera);
            if (_worldCamera != null)
                _worldCamera.cullingMask |= _originalHiddenLayers;
            if (_interiorCamera != null) Destroy(_interiorCamera.gameObject);
        }
    }
}
