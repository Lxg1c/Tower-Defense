using UnityEngine;

/// <summary>Enables the extra scenery layer for desktop builds and their Editor preview.</summary>
[DisallowMultipleComponent]
public sealed class DesktopLevelArt : MonoBehaviour
{
    private const int GroundPavingSlot = 1;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int DetailNormalMapScaleId = Shader.PropertyToID("_DetailNormalMapScale");

    [System.Serializable]
    private struct PhaseLight
    {
        [SerializeField] private Light source;
        [SerializeField, Min(0f)] private float dayIntensity;
        [SerializeField, Min(0f)] private float nightIntensity;

        public void Apply(float nightBlend)
        {
            if (source != null)
                source.intensity = Mathf.Lerp(dayIntensity, nightIntensity, nightBlend);
        }
    }

    [SerializeField] private PhaseLight[] phaseLights = System.Array.Empty<PhaseLight>();
    [SerializeField] private Material buildingContactShadows;
    [SerializeField] private Renderer approachFloor;
    [SerializeField] private Color floorTintAtNight = Color.white;
    [SerializeField] private Renderer ground;
    [SerializeField] private Material mobileGroundPaving;
    [SerializeField] private Mesh mobileGroundMesh;
    [SerializeField] private LevelGridTileSurface buildYard;
    [SerializeField] private Material mobileBuildYardPaving;
    [SerializeField] private Renderer[] mobileCityFacades = System.Array.Empty<Renderer>();

    private MaterialPropertyBlock floorProperties;

    internal Material BuildingContactShadows => buildingContactShadows;

    private void Awake()
    {
        if (ResponsiveGameplayHud.UsesDesktopBuildLayout()) return;

        if (ground != null && mobileGroundPaving != null)
        {
            var surfaces = ground.sharedMaterials;
            if (mobileGroundMesh != null && ground.TryGetComponent(out MeshFilter groundFilter))
            {
                groundFilter.sharedMesh = mobileGroundMesh;
                ground.sharedMaterials = new[] { surfaces[0], mobileGroundPaving };
            }
            else if (surfaces.Length > GroundPavingSlot)
            {
                surfaces[GroundPavingSlot] = mobileGroundPaving;
                ground.sharedMaterials = surfaces;
            }
        }

        if (buildYard != null && mobileBuildYardPaving != null)
            buildYard.UsePerCellTiles(mobileBuildYardPaving);

        foreach (var facade in mobileCityFacades)
            if (facade != null) facade.enabled = true;

        gameObject.SetActive(false);
    }

    internal void ApplyPhaseLighting(float nightBlend)
    {
        if (!isActiveAndEnabled)
            return;

        foreach (var phaseLight in phaseLights)
            phaseLight.Apply(nightBlend);

        if (approachFloor == null) return;
        floorProperties ??= new MaterialPropertyBlock();
        approachFloor.GetPropertyBlock(floorProperties);
        floorProperties.SetColor(BaseColorId, Color.Lerp(Color.white, floorTintAtNight, nightBlend));
        floorProperties.SetFloat(DetailNormalMapScaleId, GamePerformanceSettings.NormalMaps
            ? approachFloor.sharedMaterial.GetFloat(DetailNormalMapScaleId)
            : 0f);
        approachFloor.SetPropertyBlock(floorProperties);
    }
}
