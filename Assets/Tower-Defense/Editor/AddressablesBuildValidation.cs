using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;

public sealed class AddressablesBuildValidation : BuildPlayerProcessor
{
    private const string BundleIdPrefix =
        "\tInternalId: {UnityEngine.AddressableAssets.Addressables.RuntimePath}";

    // AddressablesPlayerBuildProcessor builds the catalog and stages StreamingAssets at order 1.
    public override int callbackOrder => 2;

    public override void PrepareForBuild(BuildPlayerContext context)
    {
        BuildTarget target = context.BuildPlayerOptions.target;
        if (target != EditorUserBuildSettings.activeBuildTarget)
            throw new BuildFailedException($"Switch the active build target to {target} before building.");

        ValidateCatalog(Addressables.BuildPath, target);
    }

    public static void ValidateCatalog(string addressablesFolder, BuildTarget target)
    {
        string catalog = Path.Combine(addressablesFolder, "catalog.bin");
        if (!File.Exists(catalog))
            throw new BuildFailedException($"Addressables catalog is missing for {target}: {catalog}");

        string extracted = Path.GetTempFileName();
        try
        {
            ContentCatalogData.ExtractBinaryCatalog(catalog, extracted);
            int bundleCount = 0;
            foreach (string line in File.ReadLines(extracted))
            {
                if (!line.StartsWith(BundleIdPrefix, StringComparison.Ordinal)) continue;
                string path = line.Substring(BundleIdPrefix.Length).Replace('\\', '/').TrimStart('/');
                if (!path.EndsWith(".bundle", StringComparison.Ordinal)) continue;
                if (!path.StartsWith(target + "/", StringComparison.Ordinal) ||
                    !File.Exists(Path.Combine(addressablesFolder, path)))
                    throw new BuildFailedException($"Invalid Addressables bundle path for {target}: {path}");
                bundleCount++;
            }

            if (bundleCount == 0)
                throw new BuildFailedException($"Addressables catalog contains no local bundles for {target}.");
        }
        finally
        {
            File.Delete(extracted);
        }
    }
}
