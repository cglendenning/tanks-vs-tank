using UnityEngine;

public static class TreadShredShaders
{
    public static Shader Load(string shaderName, string resourcePath = null, params string[] fallbackNames)
    {
        var shader = !string.IsNullOrEmpty(shaderName) ? Shader.Find(shaderName) : null;
        if (shader != null)
            return shader;
        if (!string.IsNullOrEmpty(resourcePath))
        {
            shader = Resources.Load<Shader>(resourcePath);
            if (shader != null)
                return shader;
        }
        if (fallbackNames != null)
        {
            for (var i = 0; i < fallbackNames.Length; i++)
            {
                var fallback = fallbackNames[i];
                if (string.IsNullOrEmpty(fallback))
                    continue;
                shader = Shader.Find(fallback);
                if (shader != null)
                    return shader;
            }
        }
        return null;
    }
}
