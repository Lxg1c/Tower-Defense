using UnityEngine;
using UnityEngine.UIElements;

// Only the model is cloned. No player, audio, input or combat scripts run in the menu.
internal sealed class R07Portrait : System.IDisposable
{
    private const int Layer = 31;
    private readonly GameObject stage;
    private readonly Camera camera;
    private readonly Light key;
    private readonly RenderTexture texture;
    private readonly R07Rig model;
    private readonly VisualElement image;
    private float from, to, elapsed;

    internal R07Portrait(R07Rig template, VisualElement image)
    {
        this.image = image;
        stage = new GameObject("R-07 equipment display");
        stage.transform.position = new Vector3(900, 900, 900);
        model = Object.Instantiate(template, stage.transform, false);
        model.GetComponentInChildren<Animator>().enabled = false;
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = Layer;
        camera = new GameObject("Portrait").AddComponent<Camera>();
        camera.enabled = false;
        camera.transform.SetParent(stage.transform, false);
        camera.orthographic = true;
        camera.orthographicSize = 2.03f;
        camera.farClipPlane = 25;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.clear;
        camera.cullingMask = 1 << Layer;
        key = new GameObject("Key light").AddComponent<Light>();
        key.transform.SetParent(stage.transform, false);
        key.type = LightType.Directional;
        key.transform.rotation = Quaternion.Euler(44, 210, 0);
        key.intensity = 2.5f;
        key.cullingMask = camera.cullingMask;
        key.enabled = false;
        texture = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32) { name = "R-07" };
        camera.targetTexture = texture;
        image.style.backgroundImage = Background.FromRenderTexture(texture);
    }

    internal void Present(R07Build kit, bool? left = null)
    {
        model.Display(kit.Chassis, kit.Left.Type, kit.Right.Type, kit.Shield > 0);
        from = camera.transform.localPosition.x;
        to = left == true ? -5.8f : left == false ? 5.8f : 3.3f;
        elapsed = 0;
        Tick();
    }

    internal void Tick()
    {
        if (elapsed >= 1) return;
        elapsed = Mathf.Min(1, elapsed + Time.unscaledDeltaTime / .5f);
        float arc = Mathf.Sin(elapsed * Mathf.PI);
        camera.transform.localPosition = new Vector3(Mathf.SmoothStep(from, to, elapsed), 4.2f + arc, 9);
        camera.transform.LookAt(stage.transform.position + Vector3.up * .72f);
        camera.orthographicSize = 2.03f - .09f * arc;
        key.enabled = true;
        try { camera.Render(); }
        finally { key.enabled = false; }
        image.MarkDirtyRepaint();
    }

    public void Dispose()
    {
        image.style.backgroundImage = StyleKeyword.Null;
        // Unloading a scene can destroy the camera before UIDocument.OnDisable.
        if (camera) camera.targetTexture = null;
        if (texture)
        {
            texture.Release();
            Object.Destroy(texture);
        }
        if (stage) Object.Destroy(stage);
    }
}
