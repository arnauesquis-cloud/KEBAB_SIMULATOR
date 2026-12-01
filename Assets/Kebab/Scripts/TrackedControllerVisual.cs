using UnityEngine;
using UnityEngine.XR;

namespace Brasa
{
    /// <summary>
    /// Mostra el model del mando Quest 3 o el model de la ma VR 3D segons el mode actiu,
    /// i anima el tancament dels dits de la ma quan l'usuari prem el Grip o el Trigger.
    /// </summary>
    public sealed class TrackedControllerVisual : MonoBehaviour
    {
        public XRNode node;
        public GameObject model;      // Model controlador Quest 3
        public GameObject handModel;  // Model ma VR 3D
        public Transform[] fingerPivots;
        public Transform thumbPivot;
        public bool isHandMode;
        public bool forceVisibleInEditor;

        private float currentCurl;

        void OnEnable()
        {
            RefreshVisuals(false);
        }

        public void SetHandMode(bool handMode)
        {
            isHandMode = handMode;
            bool shouldShow = forceVisibleInEditor || IsDeviceTracked();
            RefreshVisuals(shouldShow);
        }

        bool IsDeviceTracked()
        {
            var device = InputDevices.GetDeviceAtXRNode(node);
            return device.isValid && device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && tracked;
        }

        void RefreshVisuals(bool visible)
        {
            if (model) model.SetActive(visible && !isHandMode);
            if (handModel) handModel.SetActive(visible && isHandMode);
        }

        void Update()
        {
            bool visible = forceVisibleInEditor || IsDeviceTracked();
            RefreshVisuals(visible);

            if (visible && isHandMode && fingerPivots != null && fingerPivots.Length > 0)
            {
                var device = InputDevices.GetDeviceAtXRNode(node);
                float grip = 0f;
                float trigger = 0f;
                if (device.isValid)
                {
                    device.TryGetFeatureValue(CommonUsages.grip, out grip);
                    device.TryGetFeatureValue(CommonUsages.trigger, out trigger);
                }

                float targetCurl = Mathf.Clamp01(Mathf.Max(grip, trigger * 0.7f));
                currentCurl = Mathf.MoveTowards(currentCurl, targetCurl, Time.deltaTime * 10f);

                // Plega els dits cap al palmell quan s'agafa un objecte
                for (int i = 0; i < fingerPivots.Length; i++)
                {
                    if (!fingerPivots[i]) continue;
                    fingerPivots[i].localRotation = Quaternion.Euler(currentCurl * 72f, 0f, 0f);
                }
                if (thumbPivot)
                {
                    float side = (node == XRNode.LeftHand) ? -1f : 1f;
                    thumbPivot.localRotation = Quaternion.Euler(currentCurl * 35f, side * (-22f + currentCurl * 26f), side * (-18f));
                }
            }
        }
    }
}
