using System;
using RandomMap.Core;
using UnityEngine;

namespace RandomMap.Runtime
{
    public class StructureSpawnPoint : MonoBehaviour
    {
        StructureObjectState state;
        StructureObjectDefinition definition;
        StructureObjectStateStore store;
        GameObject actorPrefab, actor;
        public void Initialize(StructureObjectState s,StructureObjectDefinition d,GameObject prefab,StructureObjectStateStore save)
        {state=s;definition=d;actorPrefab=prefab;store=save;}
        void Update()
        {
            if(actorPrefab==null||actor!=null||state.Defeated&&definition.Kind==StructureObjectKind.BossSpawn)return;
            if(RuntimeAnchor.Instance!=null && Vector2.Distance(RuntimeAnchor.Instance.WorldPosition,transform.position)>30)return;
            TrySpawn();
        }
        public bool TrySpawn()
        {
            if(actorPrefab==null||actor!=null||state.Defeated&&definition.Kind==StructureObjectKind.BossSpawn||DateTime.UtcNow.Ticks<state.NextSpawnUtcTicks)return false;
            actor=Instantiate(actorPrefab,transform.position,Quaternion.identity,transform);
            var link=actor.GetComponent<StructureSpawnedActor>()??actor.AddComponent<StructureSpawnedActor>();link.Point=this;
            state.Spawned=true;state.Defeated=false;store.Save();return true;
        }
        public void ReportDefeated()
        {
            state.Spawned=false;state.Defeated=definition.Kind==StructureObjectKind.BossSpawn;
            state.NextSpawnUtcTicks=DateTime.UtcNow.AddSeconds(definition.SpawnCooldown).Ticks;
            store.Save();if(actor!=null)Destroy(actor);
        }
    }
    public class StructureSpawnedActor : MonoBehaviour
    {
        public StructureSpawnPoint Point;
        public void ReportDefeated(){if(Point!=null)Point.ReportDefeated();}
    }
}
