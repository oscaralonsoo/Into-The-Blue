using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.XR;
using UnityEngine.Scripting;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.XR.OpenXR.Features;
#endif

namespace IntoTheBlue
{
    /// <summary>
    /// Permite usar a la vez las manos del paciente y un mando de Quest que sostiene el terapeuta.
    /// Por defecto el visor solo sigue una cosa u otra. Activa dos extensiones de Meta:
    ///  - XR_META_simultaneous_hands_and_controllers: manos y mandos a la vez.
    ///  - XR_META_detached_controllers: los botones de un mando que no esta en la mano de quien lleva el visor.
    /// Sin esto, al coger un mando el visor deja de seguir las manos y desaparecen del juego.
    /// Se activa en Project Settings > XR Plug-in Management > OpenXR > Android.
    /// Quest Link no lo admite: al probar desde el editor hay que dejar los mandos para ver las manos.
    /// Si el visor no lo admite, la funcion se desactiva sola y el resto sigue igual.
    /// </summary>
#if UNITY_EDITOR
    [OpenXRFeature(UiName = "Therapist Controller (Into The Blue)",
        BuildTargetGroups = new[] { BuildTargetGroup.Android },
        Company = "Into The Blue",
        Desc = "Manos del paciente y mando del terapeuta a la vez en Quest 3.",
        OpenxrExtensionStrings = SimultaneousExtension + " " + DetachedExtension + " " + TouchPlusExtension,
        Version = "1.0.0",
        Category = FeatureCategory.Interaction,
        FeatureId = FeatureId)]
#endif
    public class TherapistControllerFeature : OpenXRInteractionFeature
    {
        public const string FeatureId = "com.intotheblue.openxr.therapistcontroller";

        private const string SimultaneousExtension = "XR_META_simultaneous_hands_and_controllers";
        private const string DetachedExtension = "XR_META_detached_controllers";
        private const string TouchPlusExtension = "XR_META_touch_controller_plus";

        private const string DetachedLeft = "/user/detached_controller_meta/left";
        private const string DetachedRight = "/user/detached_controller_meta/right";
        private const string DeviceName = "Therapist Controller OpenXR";

        /// <summary>Mando suelto. Solo se usan los botones A/X y B/Y.</summary>
        [Preserve, InputControlLayout(displayName = "Therapist Controller (OpenXR)")]
        public class TherapistController : UnityEngine.InputSystem.XR.XRController
        {
            [Preserve, InputControl(usage = "PrimaryButton")]
            public ButtonControl primaryButton { get; private set; }

            [Preserve, InputControl(usage = "SecondaryButton")]
            public ButtonControl secondaryButton { get; private set; }

            protected override void FinishSetup()
            {
                base.FinishSetup();
                primaryButton = GetChildControl<ButtonControl>("primaryButton");
                secondaryButton = GetChildControl<ButtonControl>("secondaryButton");
            }
        }

        // ------------------------------------------------------------------
        // Dispositivo y botones
        // ------------------------------------------------------------------

        protected override bool OnInstanceCreate(ulong xrInstance)
        {
            instance = xrInstance;
            foreach (string extension in new[] { SimultaneousExtension, DetachedExtension, TouchPlusExtension })
            {
                if (OpenXRRuntime.IsExtensionEnabled(extension)) continue;

                UnityEngine.Debug.LogWarning($"[TherapistController] El visor no admite {extension}.");
                return false;
            }
            return base.OnInstanceCreate(xrInstance);
        }

        protected override void RegisterDeviceLayout()
        {
            InputSystem.RegisterLayout(typeof(TherapistController),
                matches: new InputDeviceMatcher()
                    .WithInterface(XRUtilities.InterfaceMatchAnyVersion)
                    .WithProduct(DeviceName));
        }

        protected override void UnregisterDeviceLayout() =>
            InputSystem.RemoveLayout(nameof(TherapistController));

        protected override string GetDeviceLayoutName() => nameof(TherapistController);

        protected override void RegisterActionMapsWithRuntime()
        {
            const InputDeviceCharacteristics characteristics =
                InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.TrackedDevice;

            AddActionMap(new ActionMapConfig
            {
                name = "therapistcontroller",
                localizedName = DeviceName,
                desiredInteractionProfile = MetaQuestTouchPlusControllerProfile.profile,
                manufacturer = "Oculus",
                serialNumber = "",
                deviceInfos = new List<DeviceConfig>
                {
                    new DeviceConfig { characteristics = characteristics, userPath = DetachedLeft },
                    new DeviceConfig { characteristics = characteristics, userPath = DetachedRight }
                },
                actions = new List<ActionConfig>
                {
                    Button("primaryButton", "Primary Button", "PrimaryButton",
                        MetaQuestTouchPlusControllerProfile.buttonX, MetaQuestTouchPlusControllerProfile.buttonA),
                    Button("secondaryButton", "Secondary Button", "SecondaryButton",
                        MetaQuestTouchPlusControllerProfile.buttonY, MetaQuestTouchPlusControllerProfile.buttonB),
                    new ActionConfig
                    {
                        name = "devicePose",
                        localizedName = "Device Pose",
                        type = ActionType.Pose,
                        usages = new List<string> { "Device" },
                        bindings = new List<ActionBinding>
                        {
                            new ActionBinding
                            {
                                interactionPath = MetaQuestTouchPlusControllerProfile.grip,
                                interactionProfileName = MetaQuestTouchPlusControllerProfile.profile
                            }
                        }
                    }
                }
            });
        }

        private static ActionConfig Button(string name, string label, string usage, string left, string right) =>
            new ActionConfig
            {
                name = name,
                localizedName = label,
                type = ActionType.Binary,
                usages = new List<string> { usage },
                bindings = new List<ActionBinding> { Binding(left, DetachedLeft), Binding(right, DetachedRight) }
            };

        private static ActionBinding Binding(string path, string userPath) => new ActionBinding
        {
            interactionPath = path,
            interactionProfileName = MetaQuestTouchPlusControllerProfile.profile,
            userPaths = new List<string> { userPath }
        };

        // ------------------------------------------------------------------
        // Manos y mandos a la vez: hay que pedirlo en cada sesion de OpenXR
        // ------------------------------------------------------------------

        private const int ResumeInfoType = 1000532002;

        private ulong instance;

        [StructLayout(LayoutKind.Sequential)]
        private struct ResumeInfo
        {
            public int type;
            public IntPtr next;
        }

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int GetInstanceProcAddr(
            ulong instance, [MarshalAs(UnmanagedType.LPStr)] string name, out IntPtr function);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int ResumeSimultaneousTracking(ulong session, ref ResumeInfo info);

        protected override void OnSessionBegin(ulong xrSession)
        {
            var getProc = Marshal.GetDelegateForFunctionPointer<GetInstanceProcAddr>(xrGetInstanceProcAddr);
            int result = getProc(instance, "xrResumeSimultaneousHandsAndControllersTrackingMETA", out IntPtr function);
            if (result >= 0 && function != IntPtr.Zero)
            {
                var resume = Marshal.GetDelegateForFunctionPointer<ResumeSimultaneousTracking>(function);
                var info = new ResumeInfo { type = ResumeInfoType, next = IntPtr.Zero };
                result = resume(xrSession, ref info);
            }

            if (result >= 0 && function != IntPtr.Zero) UnityEngine.Debug.Log("[TherapistController] Manos y mandos a la vez: activado.");
            else UnityEngine.Debug.LogWarning($"[TherapistController] Manos y mandos a la vez: error {result}.");
        }
    }
}
