using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

public static class ConfigureIronSeraphOpenXr
{
    public static void Run()
    {
        const BuildTargetGroup target = BuildTargetGroup.Standalone;
        if (!AssetDatabase.IsValidFolder("Assets/XR"))
            AssetDatabase.CreateFolder("Assets", "XR");
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget general))
        {
            general = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(general, "Assets/XR/IronSeraphXRGeneralSettings.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, general, true);
        }
        if (!general.HasManagerSettingsForBuildTarget(target))
            general.CreateDefaultManagerSettingsForBuildTarget(target);
        var settings = general.SettingsForBuildTarget(target);
        if (!XRPackageMetadataStore.AssignLoader(settings.Manager, typeof(OpenXRLoader).FullName, target))
            throw new System.InvalidOperationException("Could not assign OpenXR loader");
        settings.InitManagerOnStart = true;
        FeatureHelpers.RefreshFeatures(target);
        var xr = OpenXRSettings.GetSettingsForBuildTargetGroup(target);
        if (xr == null) throw new System.InvalidOperationException("OpenXR settings not generated");
        xr.renderMode = OpenXRSettings.RenderMode.MultiPass;
        Enable<OculusTouchControllerProfile>(xr);
        Enable<MetaQuestTouchPlusControllerProfile>(xr);
        Enable<MetaQuestTouchProControllerProfile>(xr);
        Enable<ValveIndexControllerProfile>(xr);
        Enable<HTCViveControllerProfile>(xr);
        Enable<MicrosoftMotionControllerProfile>(xr);
        Enable<KHRSimpleControllerProfile>(xr);
        EditorUtility.SetDirty(settings);
        EditorUtility.SetDirty(xr);
        AssetDatabase.SaveAssets();
        Debug.Log("IRON XR CONFIGURED");
    }

    private static void Enable<T>(OpenXRSettings xr) where T : UnityEngine.XR.OpenXR.Features.OpenXRFeature
    {
        var feature = xr.GetFeature<T>();
        if (feature == null) throw new System.InvalidOperationException(typeof(T).Name + " missing");
        feature.enabled = true;
        EditorUtility.SetDirty(feature);
    }
}
