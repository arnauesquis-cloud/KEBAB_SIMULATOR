using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Management;

namespace Brasa.Online
{
    /// <summary>
    /// Nomes per provar al PC sense dos visors (s'elimina de l'escena en compilar l'APK):
    ///   -novr           no fa servir OpenXR, aixi una segona instancia no pren el visor a la primera
    ///   -host           obre la partida automaticament
    ///   -client [ip]    s'uneix automaticament (127.0.0.1 si no es diu res)
    /// Si no hi ha cap visor, crea el simulador oficial d'XRI per moure cap i mans amb teclat i ratoli.
    /// </summary>
    public sealed class PcTestBootstrap : MonoBehaviour
    {
        public GameObject simulatorPrefab;
        [Tooltip("Segons que s'espera el visor abans d'activar el simulador (Quest Link triga a arrencar).")]
        public float headsetWaitSeconds = 4f;

#if UNITY_EDITOR || UNITY_STANDALONE
        static bool autoStarted;

        // El primer moment possible: si XRGeneralSettings no te gestor, no carrega OpenXR i el visor queda lliure per a l'altra instancia.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void AvoidVrIfAsked()
        {
            autoStarted = false;
            if (NoVr() && XRGeneralSettings.Instance && !LoaderActive()) XRGeneralSettings.Instance.Manager = null;
        }

        // Per si en aquell moment la configuracio d'XR encara no estava carregada i OpenXR s'ha iniciat igualment.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void StopVrIfAsked()
        {
            if (!NoVr() || !LoaderActive()) return;
            var manager = XRGeneralSettings.Instance.Manager;
            manager.StopSubsystems();
            manager.DeinitializeLoader();
        }

        static bool LoaderActive()
        {
            var settings = XRGeneralSettings.Instance;
            return settings && settings.Manager && settings.Manager.activeLoader;
        }

        IEnumerator Start()
        {
            AutoStart();
            if (!NoVr())
            {
                float limit = Time.unscaledTime + headsetWaitSeconds;
                while (Time.unscaledTime < limit && !HasHeadset()) yield return null;
                if (HasHeadset()) yield break;
            }
            if (simulatorPrefab && !XRInteractionSimulator.instance)
                Instantiate(simulatorPrefab);
        }

        static void AutoStart()
        {
            // Una sola vegada: en desconnectar es recarrega l'escena i no volem tornar a entrar sols.
            if (autoStarted || !NetworkSession.Instance) return;
            autoStarted = true;
            if (HasArgument("-host", out _))
                NetworkSession.Instance.StartHost();
            else if (HasArgument("-client", out string ip))
                NetworkSession.Instance.StartClient(DirectIpConnection.IsIPv4(ip) ? ip : "127.0.0.1");
        }

        static bool HasHeadset() => InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;

        static bool NoVr()
        {
#if UNITY_EDITOR
            // Els jugadors virtuals de Multiplayer Play Mode tampoc no han de prendre el visor a l'editor principal.
            if (!Unity.Multiplayer.PlayMode.CurrentPlayer.IsMainEditor) return true;
#endif
            return HasArgument("-novr", out _);
        }

        static bool HasArgument(string name, out string value)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            value = i >= 0 && i + 1 < args.Length ? args[i + 1] : "";
            return i >= 0;
        }
#endif
    }
}
