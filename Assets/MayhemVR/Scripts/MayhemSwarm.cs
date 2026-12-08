using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MayhemVR
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormSwarm")]
    public sealed class MayhemSwarm : MonoBehaviour
    {
        sealed class Chain
        {
            public readonly List<Vector3Int> Cells = new List<Vector3Int>();
            public readonly List<Vector3Int> Previous = new List<Vector3Int>();
            public readonly List<MayhemSegment> Segments = new List<MayhemSegment>();
            public Vector3Int Direction;
            public float Speed, Phase;
            public float ChewRemaining;
            public int ScatterSteps,RoamSteps,HuntSteps,LowSteps,BlockedAttempts,RoamSector;
            public readonly Queue<Vector3Int> Route=new Queue<Vector3Int>();
            public Vector3Int Goal,ScatterHeading;
            public readonly Queue<Vector3Int> Recent=new Queue<Vector3Int>();
            public float UnhurtAge,UnhurtLimit;
        }
        static readonly Vector3Int[] Directions = { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down, Vector3Int.forward, Vector3Int.back };
        readonly List<Chain> chains = new List<Chain>();
        readonly Dictionary<MayhemSegment, Chain> owners = new Dictionary<MayhemSegment, Chain>();
        System.Random random = new System.Random(1);
        Vector3Int minimum = new Vector3Int(-12, 1, -12), maximum = new Vector3Int(12, 8, 12);
        float spacing = .8f;
        Material surface;
        [Serializable] public sealed class SegmentFrame
        {
            public int id; public Vector3 position; public Quaternion rotation;
            public Color color; public bool head; public float mouth;
        }
        readonly Dictionary<int, MayhemSegment> replicas = new Dictionary<int, MayhemSegment>();
        readonly Dictionary<int, SegmentFrame> replicaTargets = new Dictionary<int, SegmentFrame>();
        bool isReplica;
        int nextId=1, replicaHeads;
        public SegmentFrame[] CaptureNetworkFrame()
        {
            var result=new List<SegmentFrame>(owners.Count);
            foreach(var segment in owners.Keys) result.Add(new SegmentFrame { id=segment.NetworkId,position=segment.transform.position,rotation=segment.transform.rotation,color=segment.BodyColor,head=segment.IsHead,mouth=segment.MouthOpening });
            return result.ToArray();
        }
        public void ApplyNetworkFrame(SegmentFrame[] frame)
        {
            if(!isReplica) { Clear(); isReplica=true; }
            Running=false; EnsureMaterial(); replicaHeads=0;
            var live=new HashSet<int>();
            foreach(var item in frame)
            {
                live.Add(item.id); if(item.head) replicaHeads++;
                if(!replicas.TryGetValue(item.id,out var segment))
                {
                    var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name="Network mayhem segment";go.transform.SetParent(transform,false);
                    go.transform.position=item.position; segment=go.AddComponent<MayhemSegment>();segment.Configure(this,surface,item.color,spacing);segment.NetworkId=item.id;replicas.Add(item.id,segment);
                }
                if(segment.BodyColor!=item.color)segment.UpdateColor(item.color);
                if(segment.IsHead!=item.head)segment.SetHead(item.head);
                segment.ApplyMouth(item.mouth);replicaTargets[item.id]=item;
            }
            foreach(var id in new List<int>(replicas.Keys)) if(!live.Contains(id)) { replicas[id].gameObject.SetActive(false);DestroyOwned(replicas[id].gameObject);replicas.Remove(id);replicaTargets.Remove(id); }
        }
        readonly HashSet<Vector3Int> food = new HashSet<Vector3Int>();
        public event Action<Vector3Int> FoodEaten;
        public event Action<Vector3Int, bool> FoodBiteChanged;
        public int FoodCount => food.Count;
        public bool AvoidScenery {get;set;}
        readonly Collider[] worldObstacles=new Collider[32];
        bool WorldBlocked(Vector3Int cell)
        {
            if(!AvoidScenery) return false;
            int count=gameObject.scene.GetPhysicsScene().OverlapSphere(WorldPosition(cell),spacing*.78f,worldObstacles,~4,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++) if(worldObstacles[i].GetComponentInParent<MayhemSegment>()==null) return true;
            return false;
        }
        public void SetFood(IEnumerable<Vector3Int> cells)
        {
            food.Clear();
            foreach (var cell in cells)
            {
                if (!Inside(cell)) throw new ArgumentOutOfRangeException(nameof(cells));
                food.Add(cell);
            }
        }
        public event Action<Vector3, bool> SegmentDestroyed;
        public event Action<Vector3> UnhurtSnake {add{} remove{}} // Compatibility: idle pilots are disabled.
        public event Action<Vector3> PerfectSplit;
        public const float ChewDuration=3f;
        public bool Running { get; set; } = true;
        public int MayhemCount => isReplica?replicaHeads:chains.Count;
        public MayhemSegment Segment(int id){foreach(var segment in owners.Keys)if(segment!=null&&segment.NetworkId==id)return segment;return null;}
        public int SegmentCount => isReplica?replicas.Count:owners.Count;
        public void Initialize(int seed, Vector3Int minCell, Vector3Int maxCell, float cellSize)
        {
            if (minCell.x > maxCell.x || minCell.y > maxCell.y || minCell.z > maxCell.z) throw new ArgumentException("Minimum cells must precede maximum cells.");
            if (float.IsNaN(cellSize) || float.IsInfinity(cellSize) || cellSize <= 0) throw new ArgumentOutOfRangeException(nameof(cellSize));
            Clear(); nextId=1; minimum = minCell; maximum = maxCell; spacing = cellSize; random = new System.Random(seed); Running = true;
        }
        public bool Spawn(int length, Vector3Int head, Vector3Int direction, float stepsPerSecond, Color color)
        {
            if (length < 1 || Mathf.Abs(direction.x) + Mathf.Abs(direction.y) + Mathf.Abs(direction.z) != 1 || float.IsNaN(stepsPerSecond) || float.IsInfinity(stepsPerSecond)) return false;
            for (int i = 0; i < length; i++)
            { Vector3Int cell = head - direction * i; if (!Inside(cell) || Occupied(cell, null, false)||WorldBlocked(cell)) return false; }
            EnsureMaterial();
            var chain = new Chain { Direction = direction, Speed = Mathf.Clamp(stepsPerSecond, .2f, 24f) };
            for (int i = 0; i < length; i++)
            {
                Vector3Int cell = head - direction * i;
                GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere); orb.name = "Mayhem segment";
                orb.transform.SetParent(transform, false); orb.transform.localPosition = (Vector3)cell * spacing;
                var segment = orb.AddComponent<MayhemSegment>(); segment.Configure(this, surface, color, spacing);
                segment.NetworkId=nextId++;
                chain.Cells.Add(cell); chain.Previous.Add(cell); chain.Segments.Add(segment); owners.Add(segment, chain);
            }
            chain.RoamSector=random.Next(4);
            chain.UnhurtLimit=24+(float)random.NextDouble()*12;
            chains.Add(chain); if(chains.Count%3!=0&&food.Count>0)BeginHunt(chain);else BeginRoam(chain,30); RefreshHeads(chain); Render(chain); return true;
        }
        public Vector3 WorldPosition(Vector3Int cell) => transform.TransformPoint((Vector3)cell * spacing);
        public bool IsNear(Vector3 worldPoint, float radius)
        {
            float squared = radius * radius;
            foreach (var chain in chains) foreach (var segment in chain.Segments)
                if ((segment.transform.position - worldPoint).sqrMagnitude <= squared) return true;
            return false;
        }
        public IReadOnlyList<Vector3Int[]> SnapshotCells()
        {
            var result = new List<Vector3Int[]>(chains.Count);
            foreach (var chain in chains) result.Add(chain.Cells.ToArray()); return result;
        }
        void Update()
        {
            if(isReplica)
            {
                float blend=1-Mathf.Exp(-20*Time.deltaTime);
                foreach(var pair in replicas)
                {
                    var target=replicaTargets[pair.Key];
                    pair.Value.transform.position=Vector3.Lerp(pair.Value.transform.position,target.position,blend);
                    pair.Value.transform.rotation=Quaternion.Slerp(pair.Value.transform.rotation,target.rotation,blend);
                }
            }
            else if (Running) AdvanceSimulation(Time.deltaTime);
        }
        public void AdvanceSimulation(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            foreach (var chain in chains)
            {
                if (chain.ChewRemaining > 0)
                {
                    chain.ChewRemaining = Mathf.Max(0, chain.ChewRemaining - seconds);
                    chain.Segments[0].AnimateBite(1 - chain.ChewRemaining / ChewDuration);
                    if (chain.ChewRemaining == 0)
                    {
                        if (food.Remove(chain.Cells[0])) FoodEaten?.Invoke(chain.Cells[0]);
                        chain.Segments[0].AnimateBite(0);
                        BeginRoam(chain,18);
                    }
                }
                else
                {
                    chain.Phase += seconds * chain.Speed * (chain.ScatterSteps>0?1.25f:1f);
                    while (chain.Phase >= 1)
                    { chain.Phase -= 1; Step(chain); if (chain.ChewRemaining > 0) break; }
                }
                Render(chain);
            }
        }
        public bool Hit(MayhemSegment segment)
        {
            if (segment == null || !owners.TryGetValue(segment, out Chain chain)) return false;
            int index = chain.Segments.IndexOf(segment); if (index < 0) return false;
            chain.UnhurtAge=0;
            if (chain.ChewRemaining > 0)
            {
                chain.ChewRemaining = 0;
                chain.Segments[0].AnimateBite(0);
                FoodBiteChanged?.Invoke(chain.Cells[0], false);
            }
            Vector3 point = segment.transform.position;
            bool split = index > 0 && index < chain.Segments.Count - 1;
            bool perfect=split&&chain.Segments.Count>=7&&(index==chain.Segments.Count/2||index==(chain.Segments.Count-1)/2);
            owners.Remove(segment); segment.Unbind(); segment.gameObject.SetActive(false); DestroyOwned(segment.gameObject);
            if (split)
            {
                Chain front = CopyRange(chain, 0, index, false);
                Chain rear = CopyRange(chain, index + 1, chain.Segments.Count - index - 1, true);
                int position = chains.IndexOf(chain); chains.RemoveAt(position); chains.Insert(position, front); chains.Insert(position + 1, rear);
                SetOutwardDirection(front,chain.Direction);SetOutwardDirection(rear,-chain.Direction);
                front.ScatterHeading=PickSplitExit(front,front.Direction,Vector3Int.zero);
                rear.ScatterHeading=PickSplitExit(rear,rear.Direction,front.ScatterHeading);
                front.Direction=front.ScatterHeading;rear.Direction=rear.ScatterHeading;
                front.ScatterSteps=rear.ScatterSteps=8;
                front.UnhurtLimit=24+(float)random.NextDouble()*12;rear.UnhurtLimit=24+(float)random.NextDouble()*12;
                RefreshHeads(front);RefreshHeads(rear);
            }
            else
            {
                chain.Cells.RemoveAt(index); chain.Previous.RemoveAt(index); chain.Segments.RemoveAt(index);
                if (chain.Segments.Count == 0) chains.Remove(chain); else { SetOutwardDirection(chain, chain.Direction); RefreshHeads(chain); }
            }
            SegmentDestroyed?.Invoke(point, split);if(perfect)PerfectSplit?.Invoke(point);return true;
        }
        Chain CopyRange(Chain source, int start, int count, bool reverse)
        {
            var result = new Chain { Direction = source.Direction, Speed = source.Speed, Phase = source.Phase, RoamSector=(source.RoamSector+(reverse?2:0))&3 };
            for (int offset = 0; offset < count; offset++)
            {
                int index = reverse ? start + count - 1 - offset : start + offset;
                result.Cells.Add(source.Cells[index]); result.Previous.Add(source.Previous[index]); result.Segments.Add(source.Segments[index]); owners[source.Segments[index]] = result;
            }
            return result;
        }
        static void SetOutwardDirection(Chain chain, Vector3Int fallback) { chain.Direction = chain.Cells.Count > 1 ? chain.Cells[0] - chain.Cells[1] : fallback; }
        void BeginRoam(Chain chain,int steps)
        {
            chain.HuntSteps=0;chain.LowSteps=0;chain.Route.Clear();
            var head=chain.Cells[0];chain.RoamSector=(chain.RoamSector+1)&3;
            int quadrant=chain.RoamSector==2?3:chain.RoamSector==3?2:chain.RoamSector;
            int streetY=minimum.y;foreach(var cell in food)streetY=Mathf.Max(streetY,cell.y);
            float best=float.MinValue;var goal=head;
            for(int attempt=0;attempt<24;attempt++)
            {
                float x=((quadrant&1)==0?.15f:.55f)+(float)random.NextDouble()*.30f;
                float z=((quadrant&2)==0?.15f:.55f)+(float)random.NextDouble()*.30f;
                var candidate=new Vector3Int(minimum.x+Mathf.RoundToInt((maximum.x-minimum.x)*x),random.Next(Mathf.Min(streetY+2,maximum.y),Mathf.Min(streetY+13,maximum.y)+1),minimum.z+Mathf.RoundToInt((maximum.z-minimum.z)*z));
                if(WorldBlocked(candidate))continue;
                float distance=Mathf.Abs(candidate.x-head.x)+Mathf.Abs(candidate.z-head.z);
                foreach(var other in chains)if(other!=chain&&Manhattan(candidate-other.Goal)<24)distance-=30;
                if(distance>best){best=distance;goal=candidate;}
            }
            chain.Goal=goal;
            chain.RoamSteps=Mathf.Clamp(steps+random.Next(8,24),24,64);
        }

        void BeginHunt(Chain chain)
        {
            if(food.Count==0){BeginRoam(chain,18);return;}
            chain.Route.Clear();
            int best=int.MaxValue;
            foreach(var cell in food)
            {
                int score=Manhattan(chain.Cells[0]-cell);
                foreach(var other in chains)if(other!=chain&&other.RoamSteps==0&&other.Goal==cell)score+=24;
                if(score<best){best=score;chain.Goal=cell;}
            }
            chain.HuntSteps=Mathf.Clamp(Manhattan(chain.Cells[0]-chain.Goal)*2+8,18,1024);chain.RoamSteps=0;
        }
        bool CanStep(Chain chain,Vector3Int direction)
        {
            var next=chain.Cells[0]+direction;
            if(chain.Cells.Count>1&&next==chain.Cells[1])return false;
            return Inside(next)&&!Occupied(next,chain,true)&&!WorldBlocked(next);
        }
        Vector3Int PickSplitExit(Chain chain,Vector3Int outward,Vector3Int avoid)
        {
            Vector3Int result=outward;float best=float.MinValue;
            foreach(var candidate in Directions)
            {
                if(!CanStep(chain,candidate))continue;
                float score=Vector3.Dot(candidate,outward)*5-(candidate==avoid?100:0);
                if(score>best){best=score;result=candidate;}
            }
            return result;
        }
        void Step(Chain chain)
        {
            if(chain.ScatterSteps==0&&chain.RoamSteps==0&&food.Contains(chain.Cells[0]))
            {
                chain.Previous.Clear();chain.Previous.AddRange(chain.Cells);chain.Phase=0;chain.ChewRemaining=ChewDuration;
                FoodBiteChanged?.Invoke(chain.Cells[0],true);return;
            }
            if(chain.Cells[0].y<=minimum.y+2)chain.LowSteps++;else chain.LowSteps=0;
            if(chain.LowSteps>=7&&chain.HuntSteps==0&&!food.Contains(chain.Cells[0]))BeginRoam(chain,18);
            if(chain.ScatterSteps==0)
            {
                if(chain.RoamSteps==0&&chain.HuntSteps==0)BeginHunt(chain);
                else if(chain.RoamSteps==0&&!food.Contains(chain.Goal))BeginHunt(chain);
            }
            while(chain.Route.Count>0&&chain.Route.Peek()==chain.Cells[0])chain.Route.Dequeue();
            if(chain.ScatterSteps==0&&(chain.Route.Count==0||!CanStep(chain,chain.Route.Peek()-chain.Cells[0])))PlanRoute(chain);
            if(!TryChooseDirection(chain,out Vector3Int nextDirection))
            {
                chain.Cells.Reverse();chain.Previous.Reverse();chain.Segments.Reverse();SetOutwardDirection(chain,-chain.Direction);RefreshHeads(chain);
                if(!TryChooseDirection(chain,out nextDirection))
                {
                    chain.BlockedAttempts++;
                    if(chain.BlockedAttempts>=2&&LiftBlockedChain(chain))return;
                    chain.Previous.Clear();chain.Previous.AddRange(chain.Cells);return;
                }
            }
            chain.BlockedAttempts=0;chain.Previous.Clear();chain.Previous.AddRange(chain.Cells);
            chain.Recent.Enqueue(chain.Cells[0]);if(chain.Recent.Count>10)chain.Recent.Dequeue();
            for(int i=chain.Cells.Count-1;i>0;i--)chain.Cells[i]=chain.Cells[i-1];
            chain.Cells[0]+=nextDirection;chain.Direction=nextDirection;
            if(chain.ScatterSteps>0){chain.ScatterSteps--;if(chain.ScatterSteps==0)BeginRoam(chain,12);}
            else if(chain.RoamSteps>0){chain.RoamSteps--;if(chain.Cells[0]==chain.Goal)chain.RoamSteps=0;}
            else if(chain.HuntSteps>0){chain.HuntSteps--;if(chain.HuntSteps==0)BeginRoam(chain,14);}
        }
        bool LiftBlockedChain(Chain chain)
        {
            foreach(var cell in chain.Cells)
            {
                var raised=cell+Vector3Int.up;if(!Inside(raised))return false;
                foreach(var other in chains)if(other!=chain&&other.Cells.Contains(raised))return false;
            }
            // Escape buried street/scenery collisions by rising smoothly one cell.
            // No links are lost, reordered or teleported to another district.
            chain.Previous.Clear();chain.Previous.AddRange(chain.Cells);
            for(int i=0;i<chain.Cells.Count;i++)chain.Cells[i]+=Vector3Int.up;
            chain.Direction=Vector3Int.up;chain.BlockedAttempts=0;BeginRoam(chain,18);return true;
        }
        bool TryChooseDirection(Chain chain,out Vector3Int direction)
        {
            var candidates=(Vector3Int[])Directions.Clone();
            for(int i=candidates.Length-1;i>0;i--){int j=random.Next(i+1);var swap=candidates[i];candidates[i]=candidates[j];candidates[j]=swap;}
            float best=float.MaxValue;direction=chain.Direction;bool found=false;
            foreach(var candidate in candidates)
            {
                if(!CanStep(chain,candidate))continue;
                var next=chain.Cells[0]+candidate;
                float score=chain.ScatterSteps>0?-Vector3.Dot(candidate,chain.ScatterHeading)*100:Manhattan(next-chain.Goal);
                if(chain.ScatterSteps==0&&chain.Route.Count>0)score=Manhattan(next-chain.Route.Peek())*5;
                if(candidate==chain.Direction)score-=.35f;
                if(chain.Recent.Contains(next))score+=5;
                if(chain.RoamSteps>0&&chain.Cells[0].y<minimum.y+5&&candidate==Vector3Int.up)score-=5;
                if(score<best){best=score;direction=candidate;found=true;}
            }
            return found;
        }
        struct RouteNode {public Vector3Int Cell;public int Cost,Priority;public RouteNode(Vector3Int cell,int cost,int priority){Cell=cell;Cost=cost;Priority=priority;}}
        static void Push(List<RouteNode> heap,RouteNode node)
        {
            heap.Add(node);int i=heap.Count-1;
            while(i>0){int parent=(i-1)/2;if(heap[parent].Priority<=node.Priority)break;heap[i]=heap[parent];i=parent;}heap[i]=node;
        }
        static RouteNode Pop(List<RouteNode> heap)
        {
            var result=heap[0];var last=heap[heap.Count-1];heap.RemoveAt(heap.Count-1);if(heap.Count==0)return result;
            int i=0;while(i*2+1<heap.Count){int child=i*2+1;if(child+1<heap.Count&&heap[child+1].Priority<heap[child].Priority)child++;if(heap[child].Priority>=last.Priority)break;heap[i]=heap[child];i=child;}heap[i]=last;return result;
        }
        void PlanRoute(Chain chain)
        {
            chain.Route.Clear();var start=chain.Cells[0];var goal=chain.Goal;
            if(chain.RoamSteps>0&&start.y<minimum.y+4)goal=new Vector3Int(start.x,Mathf.Min(minimum.y+4,maximum.y),start.z);
            if(start==goal)return;
            var open=new List<RouteNode>();var costs=new Dictionary<Vector3Int,int>();var parents=new Dictionary<Vector3Int,Vector3Int>();
            costs[start]=0;Push(open,new RouteNode(start,0,Manhattan(goal-start)*10));
            var closest=start;int nearest=Manhattan(goal-start);
            for(int expanded=0;expanded<1600&&open.Count>0;expanded++)
            {
                var node=Pop(open);if(!costs.TryGetValue(node.Cell,out int known)||known!=node.Cost)continue;
                int distance=Manhattan(goal-node.Cell);if(distance<nearest){closest=node.Cell;nearest=distance;}if(distance==0)break;
                foreach(var direction in Directions)
                {
                    var next=node.Cell+direction;if(!Inside(next)||WorldBlocked(next))continue;
                    if(node.Cell==start&&!CanStep(chain,direction))continue;
                    int cost=node.Cost+10+(next.y>minimum.y+12?2:0);
                    if(costs.TryGetValue(next,out int existing)&&existing<=cost)continue;
                    costs[next]=cost;parents[next]=node.Cell;Push(open,new RouteNode(next,cost,cost+Manhattan(goal-next)*10));
                }
            }
            if(closest==start)return;
            var route=new List<Vector3Int>();for(var cell=closest;cell!=start;cell=parents[cell])route.Add(cell);route.Reverse();
            for(int i=0;i<Mathf.Min(32,route.Count);i++)chain.Route.Enqueue(route[i]);
        }
        bool Occupied(Vector3Int cell, Chain moving, bool allowOwnTail)
        {
            foreach (var chain in chains) for (int i = 0; i < chain.Cells.Count; i++)
            { if (allowOwnTail && chain == moving && i == chain.Cells.Count - 1 && chain.Cells.Count > 1) continue; if (chain.Cells[i] == cell) return true; }
            return false;
        }
        static int Manhattan(Vector3Int delta) => Mathf.Abs(delta.x) + Mathf.Abs(delta.y) + Mathf.Abs(delta.z);
        bool Inside(Vector3Int cell) => cell.x >= minimum.x && cell.x <= maximum.x && cell.y >= minimum.y && cell.y <= maximum.y && cell.z >= minimum.z && cell.z <= maximum.z;
        static void RefreshHeads(Chain chain) { for (int i = 0; i < chain.Segments.Count; i++) chain.Segments[i].SetHead(i == 0); }
        void Render(Chain chain)
        {
            for (int i = 0; i < chain.Segments.Count; i++) chain.Segments[i].transform.localPosition = Vector3.Lerp((Vector3)chain.Previous[i], (Vector3)chain.Cells[i], chain.Phase) * spacing;
            Vector3 forward = chain.ChewRemaining > 0 ? Vector3.down : (Vector3)chain.Direction;
            Vector3 up = Mathf.Abs(forward.y) > .9f ? Vector3.forward : Vector3.up;
            chain.Segments[0].transform.localRotation = Quaternion.LookRotation(forward, up);
        }
        void EnsureMaterial()
        {
            if (surface != null) return;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) throw new InvalidOperationException("No supported mayhem shader found.");
            surface = new Material(shader) { name = "Mayhem shared surface", enableInstancing = true };
            surface.EnableKeyword("_EMISSION"); if (surface.HasProperty("_Smoothness")) surface.SetFloat("_Smoothness", .3f);
        }
        public void Clear()
        {
            foreach(var replica in replicas.Values) if(replica!=null) DestroyOwned(replica.gameObject);
            replicas.Clear();replicaTargets.Clear();isReplica=false;replicaHeads=0;
            foreach (var chain in chains) foreach (var segment in chain.Segments)
            { if (segment == null) continue; segment.Unbind(); segment.gameObject.SetActive(false); DestroyOwned(segment.gameObject); }
            chains.Clear(); owners.Clear(); food.Clear();
        }
        void OnDestroy() { Clear(); if (surface != null) DestroyOwned(surface); }
        internal static void DestroyOwned(UnityEngine.Object target)
        { if (Application.isPlaying) UnityEngine.Object.Destroy(target); else UnityEngine.Object.DestroyImmediate(target); }
    }
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormSegment")]
    public sealed class MayhemSegment : MonoBehaviour
    {
        public int NetworkId {get;internal set;}
        public Color BodyColor => bodyColor;
        public bool IsHead {get;private set;}
        internal void UpdateColor(Color color) { bodyColor=color;SetHead(IsHead); }
        internal void ApplyMouth(float opening) { MouthOpening=Mathf.Clamp01(opening);if(jaw!=null) jaw.localRotation=Quaternion.Euler(42*MouthOpening,0,0); }
        Renderer body;
        Material sharedSurface;
        Color bodyColor;
        float cellSize;
        GameObject face;
        Transform jaw;
        public float MouthOpening { get; private set; }
        public void AnimateBite(float progress)
        {
            if (jaw == null) return;
            MouthOpening = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI) * Mathf.Abs(Mathf.Sin(progress * Mathf.PI * 3));
            jaw.localRotation = Quaternion.Euler(42 * MouthOpening, 0, 0);
        }
        public MayhemSwarm Owner { get; private set; }
        internal void Configure(MayhemSwarm owner, Material material, Color color, float size)
        {
            Owner = owner; bodyColor = color; cellSize = size; sharedSurface = material; body = GetComponent<Renderer>(); body.sharedMaterial = material;
            body.shadowCastingMode = ShadowCastingMode.Off; body.receiveShadows = false; SetHead(false);
        }
        internal void Unbind() { Owner = null; Collider shape = GetComponent<Collider>(); if (shape != null) shape.enabled = false; }
        internal void SetHead(bool head)
        {
            IsHead=head;
            transform.localScale = Vector3.one * cellSize * (head ? 1.48f : 1.35f); Tint(body, head ? Color.Lerp(bodyColor, Color.white, .25f) : bodyColor);
            if (head && face == null) BuildFace(); if (face != null) face.SetActive(head);
            if (!head) AnimateBite(0);
        }
        void BuildFace()
        {
            face = new GameObject("Eyes"); face.transform.SetParent(transform, false);
            AddFaceSphere("Dark mouth", new Vector3(0, -.10f, .445f), .47f, new Color(.07f,.015f,.025f));
            jaw = new GameObject("Animated lower jaw").transform;
            jaw.SetParent(face.transform, false); jaw.localPosition = new Vector3(0,-.18f,.18f);
            var lower = AddFaceSphere("Lower jaw", new Vector3(0,-.22f,.4f), .52f, bodyColor);
            lower.transform.SetParent(jaw,true);
            for(int side=-1;side<=1;side+=2)
            {
                var tooth = AddFaceSphere("Tooth",new Vector3(side*.14f,-.09f,.59f),.10f,Color.white);
                tooth.transform.SetParent(jaw,true);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                AddFaceSphere("Eye", new Vector3(side * .2f, .17f, .37f), .23f, Color.white);
                AddFaceSphere("Pupil", new Vector3(side * .2f, .18f, .472f), .1f, new Color(.015f, .025f, .04f));
            }
        }
        GameObject AddFaceSphere(string label, Vector3 position, float size, Color color)
        {
            GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere); orb.name = label; orb.transform.SetParent(face.transform, false);
            orb.transform.localPosition = position; orb.transform.localScale = Vector3.one * size;
            Collider shape = orb.GetComponent<Collider>(); shape.enabled = false; MayhemSwarm.DestroyOwned(shape);
            Renderer visual = orb.GetComponent<Renderer>(); visual.sharedMaterial = sharedSurface; visual.shadowCastingMode = ShadowCastingMode.Off; visual.receiveShadows = false; Tint(visual, color);
            return orb;
        }
        static void Tint(Renderer renderer, Color color)
        { var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", color); block.SetColor("_Color", color); block.SetColor("_EmissionColor", color * .12f); renderer.SetPropertyBlock(block); }
    }
}

