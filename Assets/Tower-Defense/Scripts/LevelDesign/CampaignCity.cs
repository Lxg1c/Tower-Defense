using UnityEngine;

// The authored district and the reusable templates for the other campaign maps.
[DisallowMultipleComponent]
public sealed class CampaignCity : MonoBehaviour
{
    [SerializeField] internal LevelGrid grid;
    [SerializeField] internal MeshCollider ground;
    [SerializeField] internal Transform playerStart;
    [SerializeField] internal Transform[] spawnPoints;
    [SerializeField] internal Transform[] groundApproach;
    [SerializeField] internal EnemyRoutePreview route;
    [SerializeField] internal DesktopLevelArt lighting;
}
