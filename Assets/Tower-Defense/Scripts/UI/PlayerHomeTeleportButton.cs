using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public class PlayerHomeTeleportButton : MonoBehaviour
{
    [Tooltip("Optional. If empty, the button finds PlayerWallet in the scene.")]
    private Transform player;
    [Tooltip("Optional. If empty, the player's scene start position is used.")]
    [SerializeField] private Transform homePointOverride;
    [SerializeField] private bool restoreStartRotation;
    [SerializeField] private bool clearVelocity = true;

    private Rigidbody playerRigidbody;
    private Vector3 homePosition;
    private Quaternion homeRotation;
    private bool homeCaptured;

    private void Start()
    {
        if (!CaptureHome())
            StartCoroutine(CaptureHomeWhenPlayerAppears());
    }

    public void TeleportToHome()
    {
        if (WaveSpawner.Instance is { IsBuildPhase: false })
            return;

        if (!homeCaptured && !CaptureHome())
            return;

        Transform target = ResolvePlayer();
        if (target == null)
            return;
        if (target.GetComponent<PlayerHealth>() is { IsGhost: true })
            return;

        if (playerRigidbody == null)
            playerRigidbody = target.GetComponent<Rigidbody>();

        if (playerRigidbody != null)
        {
            if (clearVelocity)
            {
                playerRigidbody.linearVelocity = Vector3.zero;
                playerRigidbody.angularVelocity = Vector3.zero;
            }

            playerRigidbody.position = homePosition;
            if (restoreStartRotation)
                playerRigidbody.rotation = homeRotation;
        }
        else
        {
            target.position = homePosition;
            if (restoreStartRotation)
                target.rotation = homeRotation;
        }

        Physics.SyncTransforms();
    }

    private IEnumerator CaptureHomeWhenPlayerAppears()
    {
        while (!homeCaptured)
        {
            if (CaptureHome())
                yield break;

            yield return null;
        }
    }

    private bool CaptureHome()
    {
        Transform target = ResolvePlayer();
        if (target == null)
            return false;

        playerRigidbody = target.GetComponent<Rigidbody>();
        homePosition = homePointOverride != null ? homePointOverride.position : target.position;
        homeRotation = homePointOverride != null ? homePointOverride.rotation : target.rotation;
        homeCaptured = true;
        return true;
    }

    private Transform ResolvePlayer()
    {
        if (player != null)
            return player;

        PlayerWallet wallet = PlayerWallet.Instance;
        if (wallet == null)
            wallet = FindFirstObjectByType<PlayerWallet>();

        player = wallet != null ? wallet.transform : null;
        return player;
    }
}
