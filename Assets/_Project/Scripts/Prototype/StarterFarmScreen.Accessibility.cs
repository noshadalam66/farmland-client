using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        private const string CameraSensitivityPreference = "farmland.camera_sensitivity";
        private const string CueVolumePreference = "farmland.cue_volume";
        private const string HighContrastPreference = "farmland.high_contrast";
        private readonly Dictionary<int, Vector2> cameraPointers = new Dictionary<int, Vector2>(2);
        private Vector3 farmCameraHome;
        private float farmCameraSize;
        private float cameraSensitivity;
        private float cueVolume;
        private AudioSource cueSource;
        private AudioClip savedCue;

        private void BindFarmCamera(VisualElement root)
        {
            if (plotCamera != null && farmCameraSize <= 0)
            {
                farmCameraHome = plotCamera.transform.position;
                farmCameraSize = plotCamera.orthographicSize;
            }
            root.UnregisterCallback<PointerDownEvent>(StartCameraGesture);
            root.UnregisterCallback<PointerMoveEvent>(MoveCameraGesture);
            root.UnregisterCallback<PointerUpEvent>(EndCameraGesture);
            root.UnregisterCallback<PointerCancelEvent>(CancelCameraGesture);
            root.UnregisterCallback<PointerCaptureOutEvent>(LoseCameraPointer);
            root.UnregisterCallback<WheelEvent>(ZoomFarmCamera);
            root.RegisterCallback<PointerDownEvent>(StartCameraGesture);
            root.RegisterCallback<PointerMoveEvent>(MoveCameraGesture);
            root.RegisterCallback<PointerUpEvent>(EndCameraGesture);
            root.RegisterCallback<PointerCancelEvent>(CancelCameraGesture);
            root.RegisterCallback<PointerCaptureOutEvent>(LoseCameraPointer);
            root.RegisterCallback<WheelEvent>(ZoomFarmCamera);
        }

        private bool CanMoveFarmCamera => plotCamera != null && farmCameraSize > 0 &&
            session?.SignedIn == true && terrainView == null && !selectingPlot && !selectingTownSite && !busy;

        private void StartCameraGesture(PointerDownEvent evt)
        {
            if (!CanMoveFarmCamera || evt.target != screenRoot || cameraPointers.Count == 2 ||
                (evt.pointerType != PointerType.touch && (evt.pointerType != PointerType.mouse || evt.button != 1)))
                return;
            cameraPointers[evt.pointerId] = evt.position;
            screenRoot.CapturePointer(evt.pointerId);
        }

        private void MoveCameraGesture(PointerMoveEvent evt)
        {
            if (!CanMoveFarmCamera || !cameraPointers.TryGetValue(evt.pointerId, out Vector2 previous)) return;
            Vector2 current = evt.position;
            if (cameraPointers.Count == 1 && evt.pointerType == PointerType.mouse)
                PanFarmCamera(current - previous);
            else if (cameraPointers.Count == 2)
            {
                foreach (var pointer in cameraPointers)
                {
                    if (pointer.Key == evt.pointerId) continue;
                    float before = Vector2.Distance(previous, pointer.Value);
                    float after = Vector2.Distance(current, pointer.Value);
                    if (before > 4 && after > 4)
                        SetFarmCameraZoom(Mathf.Pow(before / after, cameraSensitivity));
                    PanFarmCamera((current - previous) * 0.5f);
                    break;
                }
            }
            cameraPointers[evt.pointerId] = current;
        }

        private void EndCameraGesture(PointerUpEvent evt) => ReleaseCameraPointer(evt.pointerId);
        private void CancelCameraGesture(PointerCancelEvent evt) => ReleaseCameraPointer(evt.pointerId);
        private void LoseCameraPointer(PointerCaptureOutEvent evt) => cameraPointers.Remove(evt.pointerId);

        private void ReleaseCameraPointer(int pointerId)
        {
            if (cameraPointers.Remove(pointerId) && screenRoot.HasPointerCapture(pointerId))
                screenRoot.ReleasePointer(pointerId);
        }

        private void ZoomFarmCamera(WheelEvent evt)
        {
            if (!CanMoveFarmCamera || evt.target != screenRoot) return;
            SetFarmCameraZoom(Mathf.Exp(Mathf.Clamp(evt.delta.y, -10f, 10f) * 0.05f * cameraSensitivity));
            evt.StopPropagation();
        }

        private void SetFarmCameraZoom(float multiplier)
        {
            plotCamera.orthographicSize = Mathf.Clamp(plotCamera.orthographicSize * multiplier,
                farmCameraSize * 0.5f, farmCameraSize * 2f);
        }

        private void PanFarmCamera(Vector2 panelDelta)
        {
            float scale = 2f * plotCamera.orthographicSize / Mathf.Max(1f, screenRoot.worldBound.height);
            Vector3 right = Vector3.ProjectOnPlane(plotCamera.transform.right, Vector3.up).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(plotCamera.transform.forward, Vector3.up).normalized;
            Vector3 shift = (-right * panelDelta.x + forward * panelDelta.y) * (scale * cameraSensitivity);
            Vector3 offset = plotCamera.transform.position - farmCameraHome + shift;
            plotCamera.transform.position = farmCameraHome + Vector3.ClampMagnitude(offset, farmCameraSize);
        }

        private void AddAccessibilitySettings(VisualElement settings, VisualElement panel)
        {
            cameraSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(CameraSensitivityPreference, 1f), 0.5f, 2f);
            var sensitivity = new Slider(0.5f, 2f) { value = cameraSensitivity, showInputField = true };
            BindLabel(label => sensitivity.label = label, "Camera sensitivity", "Sensibilidad de cámara");
            sensitivity.RegisterValueChangedCallback(evt =>
            {
                cameraSensitivity = evt.newValue;
                PlayerPrefs.SetFloat(CameraSensitivityPreference, cameraSensitivity);
                PlayerPrefs.Save();
            });
            settings.Add(sensitivity);
            settings.Add(LocalizedText(new Button(() =>
            {
                if (plotCamera == null || farmCameraSize <= 0 || terrainView != null) return;
                plotCamera.transform.position = farmCameraHome;
                plotCamera.orthographicSize = farmCameraSize;
            }), "Reset farm camera", "Restablecer cámara de la granja"));
            settings.Add(LocalizedText(new Label { style = { whiteSpace = WhiteSpace.Normal } },
                "Farm camera: right-drag and scroll, or drag and pinch with two fingers. Use the map controls in generated worlds.",
                "Cámara de la granja: arrastra con el botón derecho y usa la rueda, o arrastra y pellizca con dos dedos. Usa los controles del mapa en mundos generados."));

            cueVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(CueVolumePreference, 0.35f));
            var volume = new Slider(0f, 1f) { value = cueVolume, showInputField = true };
            BindLabel(label => volume.label = label, "Save sound volume", "Volumen del sonido de guardado");
            volume.RegisterValueChangedCallback(evt =>
            {
                cueVolume = evt.newValue;
                PlayerPrefs.SetFloat(CueVolumePreference, cueVolume);
                PlayerPrefs.Save();
            });
            settings.Add(volume);

            var contrast = new Toggle { value = PlayerPrefs.GetInt(HighContrastPreference) != 0 };
            BindLabel(label => contrast.text = label, "High-contrast status", "Estado de alto contraste");
            panel.EnableInClassList("farmland-high-contrast", contrast.value);
            contrast.RegisterValueChangedCallback(evt =>
            {
                panel.EnableInClassList("farmland-high-contrast", evt.newValue);
                PlayerPrefs.SetInt(HighContrastPreference, evt.newValue ? 1 : 0);
                PlayerPrefs.Save();
            });
            settings.Add(contrast);
        }

        private void PlaySaveCue()
        {
            if (cueVolume <= 0) return;
            if (cueSource == null)
            {
                cueSource = gameObject.AddComponent<AudioSource>();
                cueSource.playOnAwake = false;
                cueSource.spatialBlend = 0;
            }
            if (savedCue == null)
            {
                const int rate = 44100;
                var samples = new float[rate / 8];
                for (int i = 0; i < samples.Length; i++)
                {
                    float progress = (float)i / samples.Length;
                    float envelope = Mathf.Min(1f, progress * 16f) * (1f - progress);
                    samples[i] = 0.2f * envelope * Mathf.Sin(2f * Mathf.PI * 660f * i / rate);
                }
                savedCue = AudioClip.Create("Farm action saved", samples.Length, 1, rate, false);
                savedCue.SetData(samples, 0);
            }
            cueSource.PlayOneShot(savedCue, cueVolume);
        }
    }
}
