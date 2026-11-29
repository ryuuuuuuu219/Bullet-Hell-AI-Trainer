using UnityEngine;

namespace Script
{
    // Inspector-driven authoring preview. Battle mode rules and campaign progress belong to later phases.
    public sealed class StageFormationPreview : MonoBehaviour
    {
        public StageData stage;
        public ShipBuildData playerBuild=new ShipBuildData();
        public Material material;
        public ResolvedStageFormation Resolved { get; private set; }
        public BattleshipInstance Player { get; private set; }
        private Material ownedMaterial;
        private void Start()
        {
            stage.Validate();
            if(material==null) { ownedMaterial=new Material(Shader.Find("Battleship/TilingTest")); material=ownedMaterial; }
            Player=ShipBuilder.Build(playerBuild,material,stage.playerPosition,stage.playerHeading,true,true);
            Player.transform.SetParent(transform,true); Player.GetComponent<ShipMovement>().halfExtent=stage.halfExtent;
            Resolved=StageFormationRuntime.Spawn(stage,Player,material); Resolved.Root.transform.SetParent(transform,true);
        }
        private void OnDestroy() { if(ownedMaterial!=null) Destroy(ownedMaterial); }
    }
}
