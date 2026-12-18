using UnityEngine;
using UnityEngine.Rendering;

namespace EvaVr.Visuals
{
    /// <summary>Installed packages do not determine which render pipeline is active.</summary>
    public static class RuntimeShader
    {
        public static Shader SelectLit()
        {
            bool builtIn = GraphicsSettings.currentRenderPipeline == null;
            string primary = builtIn ? "Standard" : "Universal Render Pipeline/Lit";
            string fallback = builtIn ? "Unlit/Color" : "Universal Render Pipeline/Unlit";
            Shader shader = Shader.Find(primary);
            if (shader != null && shader.isSupported) return shader;
            shader = Shader.Find(fallback);
            if (shader != null && shader.isSupported) return shader;
            throw new System.InvalidOperationException(
                $"Не найден поддерживаемый шейдер {primary} или {fallback}. Проверь настройки Render Pipeline.");
        }
    }
}
