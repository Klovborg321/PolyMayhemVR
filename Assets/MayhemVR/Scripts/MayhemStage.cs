using UnityEngine;
namespace MayhemVR
{
    [DisallowMultipleComponent]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormStage")]
    public sealed class MayhemStage : MonoBehaviour
    {
        [Tooltip("Disable free flight on this course; ladders still work.")] public bool groundedMovement;
        [Tooltip("Shown when you win this stage.")] public string stageName="City";
        [Tooltip("Center of the battle area; place one metre above the street.")] [UnityEngine.Serialization.FormerlySerializedAs("fruitSquare")] public Transform battleCenter;
        public Transform fruitSquare {get=>battleCenter;set=>battleCenter=value;}
        [Tooltip("Root position and facing of the flying player.")] public Transform playerSpawn;
        [Header("PvP spawn locations")]
        [Tooltip("Blue team spawn anchor. Point its forward arrow into the course. Convoy uses A for escorts.")]public Transform pvpSpawnA;
        [Tooltip("Red team spawn anchor. Convoy uses B for attackers and swaps teams for round two.")]public Transform pvpSpawnB;
        [Tooltip("Optional playable area (inside the walls). Zero size uses the extent of every mesh in the scene.")] public Vector3 playAreaCenter;public Vector2 playAreaSize;
        [Tooltip("Random chooses a different mission on replay.")] public MayhemMission mission=MayhemMission.Random;
        public MayhemMission[] availableMissions={MayhemMission.Invasion,MayhemMission.HiddenFlag,MayhemMission.Sabotage,MayhemMission.Convoy};
        [Tooltip("Optional checked hiding spots; runtime also finds concealed positions.")] public Transform[] hidingSpots;
        [Tooltip("Optional road waypoints for the long truck. Leave empty for automatic street routing.")] public Transform[] convoyRoute;
        [Tooltip("Football pitch centre at ground height; local Z points between goals.")] public Transform footballCenter;
        [Tooltip("Playable pitch half-width and half-length, in metres.")] public Vector2 footballHalfSize=new Vector2(30,45);
        public bool footballUsesSceneGoals;
        public float footballGoalHalfWidth=6,footballGoalHeight=7;
        [Tooltip("Optional eight spawn markers: four blue, then four red.")] public Transform[] footballSpawns;
        [Tooltip("Optional two goal centres: blue then red; also useful as authoring references.")] public Transform[] footballGoals;
        [Tooltip("Building centre to defend, at ground height.")] public Transform defenceCenter;
        [Tooltip("Zombies crossing this radius damage the building.")] public float defenceRadius=12;
        [Tooltip("Optional authored fence centre. Its local X/Z axes define the breach rectangle.")] public Transform defenceBoundary;
        [Tooltip("Half-width and half-depth of the fence. Zero keeps the circular defence rule.")] public Vector2 defenceHalfSize;
        [Tooltip("Openings in the defence fence; walkers navigate through these openings.")] public Transform[] zombieGates;
        [Tooltip("Distant approach start for each corresponding fence opening.")] public Transform[] zombieEntryPoints;
        [Tooltip("Existing building to defend in co-op; prevents a procedural bunker being placed over it.")] public GameObject defenceStructure;
        void OnDrawGizmosSelected()
        {
            DrawSpawn(pvpSpawnA,new Color(.1f,.6f,1));DrawSpawn(pvpSpawnB,new Color(1,.2f,.15f));
            if(defenceBoundary==null||defenceHalfSize.x<=0||defenceHalfSize.y<=0)return;
            Gizmos.color=Color.cyan;Gizmos.matrix=Matrix4x4.TRS(defenceBoundary.position,defenceBoundary.rotation,Vector3.one);Gizmos.DrawWireCube(Vector3.up,new Vector3(defenceHalfSize.x*2,2,defenceHalfSize.y*2));Gizmos.matrix=Matrix4x4.identity;
            if(zombieGates!=null)foreach(var gate in zombieGates)if(gate!=null)Gizmos.DrawWireSphere(gate.position,2);
        }
        static void DrawSpawn(Transform marker,Color colour){if(marker==null)return;Gizmos.color=colour;Gizmos.DrawWireSphere(marker.position+Vector3.up,.55f);Gizmos.DrawLine(marker.position,marker.position+marker.forward*2);Gizmos.DrawLine(marker.position+marker.forward*2,marker.position+marker.forward*1.5f+marker.right*.35f);Gizmos.DrawLine(marker.position+marker.forward*2,marker.position+marker.forward*1.5f-marker.right*.35f);}
        void Start(){if(FindAnyObjectByType<MayhemGame>()==null)new GameObject("Mayhem").AddComponent<MayhemGame>();}
    }
}
