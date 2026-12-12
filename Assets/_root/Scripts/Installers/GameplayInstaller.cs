using _root.Scripts.Brains.AI;
using _root.Scripts.Combat;
using Brains;
using Components;
using UnityEngine;
using Zenject;

public class GameplayInstaller : MonoInstaller
{
    private const string HANG_BRANCH = "Branch X";

    private static readonly Vector3 _playerPosition = new Vector3(0f, 2f, 0f);
    private static readonly Vector3 _aiPosition = new Vector3(6f, 2f, 0f);

    [SerializeField] private Unit _unitPrefab;
    [SerializeField] private Bow _bowPrefab;
    [SerializeField] private Shader _bloodShader;
    [SerializeField] private Cursor _cursor;

    public PlayerUnitBrian PlayerUnitBrian { get; private set; }
    public PlayerZhmyhBrian PlayerBrain { get; private set; }

    public override void InstallBindings()
    {
        UnityEngine.Cursor.visible = false;

        Container.Bind<Cursor>().FromInstance(_cursor).AsSingle();
        Container.Bind<IImpactLookup>().FromInstance(CreateImpacts()).AsSingle();

        GameObject player = Container.InstantiatePrefab(_unitPrefab);
        PlayerBrain = Container.InstantiateComponent<PlayerZhmyhBrian>(player);
        PlayerBrain.name = "Player";
        PlayerBrain.Init();
        PlayerBrain.Transform.position = _playerPosition;
        Container.Bind<PlayerZhmyhBrian>().FromInstance(PlayerBrain).AsSingle();

        //GameObject opponent = Container.InstantiatePrefab(_unitPrefab);
        //AIZhmyhBrian ai = Container.InstantiateComponent<AIZhmyhBrian>(opponent);
        //ai.name = "AI";
        //ai.Init(PlayerBrain.Unit.Timeflow);
        //ai.Transform.position = _aiPosition;
        //
        //if (_bowPrefab != null)
        //{
        //    GameObject bowObject = Container.InstantiatePrefab(_bowPrefab);
        //    ai.Arm(bowObject.GetComponent<Bow>());
        //}
        //
        //ai.AimAt(PlayerBrain.Transform);
        //GameObject branch = GameObject.Find(HANG_BRANCH);
        //ai.PerchOn(branch != null ? branch.transform : null);
    }

    private IImpactLookup CreateImpacts()
    {
        GameObject marks = new GameObject("ImpactMarks");
        BloodDroplets droplets = marks.AddComponent<BloodDroplets>();
        BloodStainPool stains = marks.AddComponent<BloodStainPool>();
        SolidImpactBurst solid = marks.AddComponent<SolidImpactBurst>();
        droplets.Init(_bloodShader);
        stains.Init(_bloodShader);
        solid.Init(_bloodShader);
        return new DamageBloodLookup(new BloodSpray(droplets, stains), solid);
    }
}
