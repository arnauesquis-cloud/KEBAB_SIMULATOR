using UnityEngine;
using UnityEngine.UI;

namespace Brasa
{
    /// <summary>
    /// Controlador del Canvas World Space (Apartat 4: XRPokeInteractor):
    /// quan es prem el boto UI amb el dit o el controlador (Poke), canvia el color d'un objecte 3D,
    /// commuta un indicador lluminos i actualitza el missatge en pantalla.
    /// </summary>
    public sealed class WorldSpacePokeUIController : MonoBehaviour
    {
        public Button pokeUiButton;
        public Text statusText;
        public Image buttonBackground;
        public MeshRenderer targetTotemRenderer;
        public Light targetAccentLight;
        public Material[] cycleMaterials;

        public int pressCount = 0;
        private int currentMatIndex = 0;

        void Awake()
        {
            if (pokeUiButton)
            {
                pokeUiButton.onClick.RemoveListener(OnPokeButtonPressed);
                pokeUiButton.onClick.AddListener(OnPokeButtonPressed);
            }
        }

        public void OnPokeButtonPressed()
        {
            pressCount++;
            if (cycleMaterials != null && cycleMaterials.Length > 0 && targetTotemRenderer)
            {
                currentMatIndex = (currentMatIndex + 1) % cycleMaterials.Length;
                targetTotemRenderer.sharedMaterial = cycleMaterials[currentMatIndex];
            }
            if (targetAccentLight)
            {
                targetAccentLight.enabled = true;
                targetAccentLight.color = (pressCount % 2 == 1) ? new Color(0.35f, 0.92f, 0.52f) : new Color(0.95f, 0.72f, 0.25f);
            }
            if (buttonBackground)
            {
                buttonBackground.color = (pressCount % 2 == 1) ? new Color(0.18f, 0.62f, 0.34f, 1f) : new Color(0.75f, 0.48f, 0.14f, 1f);
            }
            if (statusText)
            {
                statusText.text = $"ESTAT: ACTIVAT AMB POKE!\nPulsacions: {pressCount} · Color Totem #{currentMatIndex + 1}";
            }
        }
    }
}
