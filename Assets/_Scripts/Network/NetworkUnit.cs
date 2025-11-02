using System.Collections;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
public class NetworkUnit : NetworkBehaviour, INetworkSerializable
{
    public string OwnerId; 

    private NetworkVariable<GamePlayer> ownerNetVar = new NetworkVariable<GamePlayer>(); 
    private NetworkVariable<int>.OnValueChangedDelegate attackStackHandler; 
    private NetworkVariable<int>.OnValueChangedDelegate defenseStackHandler; 
    [SerializeField] private GameObject chevronPrefab; 
    [SerializeField] private GameObject shieldPrefab;  
    [SerializeField] private Transform chevronContainer; 
    [SerializeField] private Transform shieldContainer;  
    [SerializeField] private AudioClip attackSFX; // Assign this in the Unity Editor
    // terrain Bonus 
    public int attackBonus = 4;
    public int defenseBonus = 3;
    public int resourceBonus = 3;
    public int healingBonus = 3;
    [SerializeField] public Color Player1color;
    [SerializeField] public Color Player2color;

    [SerializeField] private Slider hpSlider;
    [SerializeField] private TextMeshProUGUI attackPowerText;
    [SerializeField] private Canvas canvasTransform;

    public UnitType Type { get; private set; }
    private int MaxHP { get; set; }       // Still your local property
    public int CurrentHP { get; private set; }
    public int AttackPower { get; private set; }
    public int Cost { get; private set; }
    //public GamePlayer Owner { get; private set; }
    public GamePlayer Owner => ownerNetVar.Value; 
    // NetworkVariables for runtime values
    public NetworkVariable<int> currentHP = new NetworkVariable<int>();
    private NetworkVariable<int> attackPower = new NetworkVariable<int>();
    private NetworkVariable<int> maxHP = new NetworkVariable<int>();
    public NetworkVariable<Vector2Int> gridPosition = new NetworkVariable<Vector2Int>();

    public int unitID;
    public Vector3 position;

    // ---------------------------------------------------------------
    // --- NEW FIELDS for permanent, stackable bonuses
    // ---------------------------------------------------------------
    // We'll record the "base" stats so we can keep applying new bonuses
    private int baseMaxHP;
    private int baseAttackPower;

    // We'll track how many times we've triggered defense or attack tiles
    private NetworkVariable<int> defenseStacks = new NetworkVariable<int>(0);
    private NetworkVariable<int> attackStacks = new NetworkVariable<int>(0);

    private bool HasPerk<T>() where T : PerkLogic => GetComponentInChildren<T>() != null;

    private const string SPR_TANK_ENTRENCHED = "Perks/Sprites/Tank_Entrenched_perk/Tank_Entrenched_perk";
    private const string SPR_JEEP_DRIVEBY = "Perks/Sprites/DriveByShooting/DriveByShooting_0";
    private const string SPR_SOLDIER_TOSS = "Perks/Sprites/Soldier_Throw/Soldier_Throw";

    public NetworkVariable<bool> perksEnabled =
    new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    

    [SerializeField] private Transform perksRoot;   // optional: assign a child that holds all perk scripts
    private List<PerkLogic> _perksCache;


    //SelectedUnitPanel bar info; 
    //  UI helpers (read-only; safe on clients)
    // UI helpers (read-only; safe on clients) ===
    public int MaxHPNet => maxHP.Value;                                    
    public int DefenseStacksCount => defenseStacks.Value;                  
    public int DefenseBonusPerStack => defenseBonus;                       
    public int TotalDefenseMitigation => defenseStacks.Value * defenseBonus;

    // New! Notify UI when any stat changes
    public event System.Action StatsChanged; // New!


    public float DamageReductionPercentAgainst(int incomingDamage)          
    {
        int m = TotalDefenseMitigation;
        incomingDamage = Mathf.Max(1, incomingDamage);
        return Mathf.Clamp01((float)m / incomingDamage) * 100f;
    }
    // End of SelectedUnitPanel bar info;
    private Unity.Netcode.NetworkVariable<bool>.OnValueChangedDelegate perksEnabledHandler;
    // ---------------------------------------------------------------
    //         INIT & SETUP (unchanged except new lines)
    // ---------------------------------------------------------------
    private void Awake()
    {
        var sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
            originalSprite = sr.sprite;
        _perksCache = new List<PerkLogic>(GetComponentsInChildren<PerkLogic>(true));
    }
    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref unitID);
        serializer.SerializeValue(ref position);
    }
    public static int GetCost(UnitType type)
    {
        switch (type)
        {
            case UnitType.Tank: return 4;
            case UnitType.Jeep: return 2;
            case UnitType.Soldier: return 1;
            default: return 0;
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void InitializeServerRpc(UnitType type, Vector2Int pos, ulong ownerId)
    {
        Type = type;
        //Owner = (ownerId == 0) ? GamePlayer.Player1 : GamePlayer.Player2;
        ownerNetVar.Value = (ownerId == 0) ? GamePlayer.Player1 : GamePlayer.Player2; 
        if (LogControl.Debug_Lvl2)
            Debug.Log($"[Server] Initializing unit at {pos} for {Owner}");

        // Set unit stats
        switch (type)
        {
            case UnitType.Tank:
                MaxHP = 12;
                AttackPower = 5;
                Cost = GetCost(UnitType.Tank);
                break;
            case UnitType.Jeep:
                MaxHP = 6;
                AttackPower = 3;
                Cost = GetCost(UnitType.Jeep);
                break;
            case UnitType.Soldier:
                MaxHP = 3;
                AttackPower = 1;
                Cost = GetCost(UnitType.Soldier);
                break;
        }
        CurrentHP = MaxHP;

        // --- NEW: Store the "base" stats for permanent reference
        baseMaxHP = MaxHP;
        baseAttackPower = AttackPower;
        // --------------------------------------------------------

        // Removed: ResourceManager.Instance.SpendResources(Owner, Cost);
        // Resources are now spent only in SpawnUnitServerRpc before this is called

        // Sync NetVars
        // --- CHANGED: Instead of directly using MaxHP as "getInitialHP",
        //              we'll keep your existing GetInitialHP() for continuity 
        maxHP.Value = MaxHP;               // Start with base Max HP
        currentHP.Value = MaxHP;       // e.g. 10 for Tanks, 6 for Jeeps, 3 for Soldiers
        attackPower.Value = GetInitialAttackPower();

        // Occupant references
        gridPosition.Value = pos;
        var cell = GridManager.Instance.GetCell(pos.x, pos.y);
        cell?.SetOccupyingUnit(this);

        // Re-parent under "Units"
        RequestParentServerRpc("Units");

        // Visual color  Color.yellow : Color.cyan,
        UpdateUnitVisualsClientRpc(Owner == GamePlayer.Player1 ? Player1color : Player2color,
                                   Owner == GamePlayer.Player2);

        if (LogControl.Debug_Lvl2)
            Debug.Log($"[Server] Finalizing unit spawn at {gridPosition.Value}");

        // OPTIONAL: place it visually right away with forced move
        MoveUnitServerRpc(pos, true);
    }
    /*
    [ClientRpc]
    private void UpdateUnitVisualsClientRpc(Color unitColor, bool flipSprite)
    {
        SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null) sr.color = unitColor;

        // Flip the sprite if Player 2
        transform.localScale = flipSprite ? new Vector3(-1, 1, 1) : Vector3.one;
        canvasTransform.transform.localScale = flipSprite ? new Vector3(-1, 1, 1) : Vector3.one;
    }
    */
    [ClientRpc]
    private void UpdateUnitVisualsClientRpc(Color unitColor, bool flipSprite)
    {
        SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
        {
            sr.color = unitColor;
            sr.flipX = flipSprite;  // Only flip the sprite
        }

        // Leave the canvas alone so text is never reversed
        canvasTransform.transform.localScale = Vector3.one;
    }
    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            currentHP.Value = MaxHP;
            attackPower.Value = GetInitialAttackPower();
        }
        perksEnabledHandler = (bool oldVal, bool newVal) => ApplyPerksEnabledLocal(newVal); // New!
        perksEnabled.OnValueChanged += perksEnabledHandler;                                   // New!

        if (IsClient)
        {
            // Subscribe to changes
            gridPosition.OnValueChanged += OnGridPositionChanged;
            currentHP.OnValueChanged += OnHPChanged;
            attackPower.OnValueChanged += OnAttackPowerChanged;
            maxHP.OnValueChanged += OnMaxHPChanged;

            // Correctly typed delegates
            //attackStackHandler = (int oldVal, int newVal) => UpdateBonusIcons(); //  fixed
            //defenseStackHandler = (int oldVal, int newVal) => UpdateBonusIcons(); //  fixed
            attackStackHandler = (int oldVal, int newVal) => { UpdateBonusIcons(); StatsChanged?.Invoke(); };  // New!
            defenseStackHandler = (int oldVal, int newVal) => { UpdateBonusIcons(); StatsChanged?.Invoke(); };  // New!


            attackStacks.OnValueChanged += attackStackHandler; //  no more error
            defenseStacks.OnValueChanged += defenseStackHandler; //  no more error

            StartCoroutine(DelayedIconUpdate());
            // --- New! Prime local mirrors so client UI is correct immediately ---
            AttackPower = attackPower.Value;   // <- prevents "0" attack on first open
            MaxHP = maxHP.Value;         // <- keeps local MaxHP property synced
        }

        UpdateUI();
        ApplyPerksEnabledLocal(perksEnabled.Value);
    }
    private IEnumerator DelayedIconUpdate() 
    {
        yield return new WaitForSeconds(0.2f); // Enough time for parenting/render updates
        UpdateBonusIcons();
    }
    public override void OnNetworkDespawn()
    {
        if (LogControl.Debug_Lvl2)
            Debug.Log($"[Client] Unit {unitID} despawned.");

        if (!IsServer)
        {
            gridPosition.OnValueChanged -= OnGridPositionChanged;
            currentHP.OnValueChanged -= OnHPChanged;
            attackPower.OnValueChanged -= OnAttackPowerChanged;

            // --- NEW: unhook from maxHP changes
            maxHP.OnValueChanged -= OnMaxHPChanged;
        }
        attackStacks.OnValueChanged -= attackStackHandler;
        defenseStacks.OnValueChanged -= defenseStackHandler;

        if (perksEnabledHandler != null)                                    // New!
            perksEnabled.OnValueChanged -= perksEnabledHandler;             // New!
    }
    // ---------------------------------------
    //         UI HELPER METHODS
    // ---------------------------------------
    private void UpdateUI()
    {
        // If you have 0 maxHP in netvar, skip to avoid dividing by zero
        if (hpSlider && maxHP.Value > 0)
        {
            hpSlider.value = (float)currentHP.Value / maxHP.Value;
        }

        if (attackPowerText)
        {
            attackPowerText.text = attackPower.Value.ToString();
        }
    }
    private void OnHPChanged(int oldHP, int newHP)
    {
        if (LogControl.Debug_Lvl2)
            Debug.Log($"[Client] Unit {unitID} HP changed {oldHP} -> {newHP}");
        UpdateUI();
        StatsChanged?.Invoke(); // New!
    }
    private void OnAttackPowerChanged(int oldAP, int newAP)
    {
        if (LogControl.Debug_Lvl2)
            Debug.Log($"[Client] Unit {unitID} Attack changed {oldAP} -> {newAP}");
        AttackPower = newAP;
        UpdateUI();
        UpdateBonusIcons();
        StatsChanged?.Invoke(); // New!
    }

    // --- NEW: track changes to maxHP (similar to Attack)
    private void OnMaxHPChanged(int oldVal, int newVal)
    {
        if (LogControl.Debug_Lvl2)
            Debug.Log($"[Client] Unit {unitID} maxHP changed {oldVal} -> {newVal}");
        MaxHP = newVal;    // store the new max in your local property
        UpdateUI();
        UpdateBonusIcons();
        StatsChanged?.Invoke(); // New!
    }

    // ---------------------------------------
    //          MOVEMENT & POSITION
    // ---------------------------------------
    [ServerRpc(RequireOwnership = false)]
    public void MoveForwardServerRpc()
    {
        if (LogControl.Debug_Lvl2)
            Debug.Log($"[Server] MoveForward => {unitID} owned by {Owner}");
                // Tank Entrenched: gated by perksEnabled
        var ent = GetComponentInChildren<Perk_TankEntrenched>();
        if (perksEnabled.Value && Type == UnitType.Tank && ent != null && !ent.TryConsumeMoveAllowanceServer())
        {
            if (LogControl.Debug_Lvl2) Debug.Log("[Server] Tank Entrenched: skipping move this turn.");
            return;
        }
        //end of skip turn Tank Entrenched: move only every other turn (local to the perk)

        int maxSteps = Type == UnitType.Jeep ? 2 : 1;
        Vector2Int startPos = gridPosition.Value;
        Vector2Int nextPos = startPos;

        int stepDir = Owner == GamePlayer.Player1 ? 1 : -1;

        for (int step = 1; step <= maxSteps; step++)
        {
            Vector2Int candidatePos = new Vector2Int(nextPos.x + stepDir, nextPos.y);

            if (!GridManager.Instance.IsValidPosition(candidatePos.x, candidatePos.y))
            {
                break; // stop at edge
            }

            var cell = GridManager.Instance.GetCell(candidatePos.x, candidatePos.y);

            if (cell.IsOccupied())
            {
                if (cell.OccupyingUnit.Owner != this.Owner)
                {
                    // Only attack if adjacent (1st step)
                    if (step == 1)
                    {
                        StartCoroutine(PlayAttackThenStrike(cell.OccupyingUnit.NetworkObjectId)); 
                    }
                    else
                    {
                        if (LogControl.Debug_Lvl2)
                            Debug.Log("[Server] Enemy detected beyond step 1 — not attackable.");
                    }
                }
                else
                {
                    if (LogControl.Debug_Lvl2)
                        Debug.Log("[Server] Blocked by friendly unit.");
                }

                break; // Blocked — stop moving further
            }

            // Not blocked — move forward
            nextPos = candidatePos;
        }

        if (nextPos != startPos)
        {
            MoveUnitServerRpc(nextPos, true);
        }
        else
        {
            if (LogControl.Debug_Lvl2)
                Debug.Log("[Server] No movement executed.");
        }
    }

    private IEnumerator PlayAttackThenStrike(ulong targetId) 
    {
        float attackDuration=0.2f;
        var ps = GetComponentInChildren<ParticleSystem>();
        if (ps != null)
            attackDuration = ps.main.duration;
        PlaySfxClientRpc();
        PlayParticleEffectClientRpc(); // Trigger attack visual
        yield return new WaitForSeconds(attackDuration); // Match the visual timing
        AttackUnitServerRpc(targetId); // Then do the real attack
    }


    /// <summary>
    /// The single function that actually updates occupant references
    /// and triggers the smooth client-side movement.
    /// </summary>
    [ServerRpc(RequireOwnership = false)]
    public void MoveUnitServerRpc(Vector2Int newPosition, bool forceMove = false)
    {
        // Debug.Log($"[Server] MoveUnitServerRpc => {unitID}, newPos={newPosition}, force={forceMove}");

        // If not forced, do adjacency checks
        if (!forceMove && !IsValidMove(newPosition))
        {
            if (LogControl.Debug_Lvl2)
                Debug.LogError($"[Server] Invalid move to {newPosition}!");
            return;
        }

        var targetCell = GridManager.Instance.GetCell(newPosition.x, newPosition.y);
        if (!forceMove && (targetCell == null || targetCell.IsOccupied()))
        {
            if (LogControl.Debug_Lvl2)
                Debug.LogError($"[Server] Move failed => cell is occupied or invalid.");
            return;
        }

        // Clear old occupant
        var oldCell = GridManager.Instance.GetCell(gridPosition.Value.x, gridPosition.Value.y);
        oldCell?.ClearOccupant();

        // Occupy new cell
        gridPosition.Value = newPosition;
        targetCell?.SetOccupyingUnit(this);

        TurnManager.Instance.CheckWinAfterMove(Owner, newPosition);   
        // --- NEW: After occupying the new cell, apply permanent bonus if any
        ApplyTerrainBonusServerRpc();
        // Replace the problematic line with the following:
        Vector2Int fromPos = oldCell != null ? new Vector2Int(oldCell.Row, oldCell.Col) : gridPosition.Value; // store old
        if (perksEnabled.Value)
        {
            foreach (var perk in GetComponentsInChildren<PerkLogic>(true)) // true = include inactive
                if (perk && perk.isActiveAndEnabled)
                    perk.OnMove(fromPos, newPosition);
        }


        // PRE-MOVE sprite flips (run for forced and normal moves)
        if (perksEnabled.Value)
        {
            if (Type == UnitType.Tank && HasPerk<Perk_TankEntrenched>()) ChangeSpriteClientRpc("");              // show Original while moving
            if (Type == UnitType.Jeep && HasPerk<Perk_DriveByShooting>()) ChangeSpriteClientRpc(SPR_JEEP_DRIVEBY);
        }


        // Animate on clients (including Host)
        var finalPos = GridManager.Instance.GetWorldPosition(newPosition.x, newPosition.y);
        MoveUnitClientRpc(finalPos);
        MoveCompleteClientRpc(fromPos, newPosition, OwnerClientId); // New!
        StartCoroutine(AfterMoveEndSprites(0.5f)); // match your SmoothMoveRoutine duration

        if (LogControl.Debug_Lvl2)
            Debug.Log($"[Server] Unit {unitID} -> {newPosition} OK (force={forceMove})");
    }
    [ClientRpc]                                                     // New!
    private void MoveCompleteClientRpc(Vector2Int from, Vector2Int to, ulong ownerId) // New!
    {
        if (NetworkManager.Singleton.LocalClientId != ownerId) return; // New!
        TutorialEvents.RaiseUnitMoved(from, to);                       // New!
    }

    private IEnumerator AfterMoveEndSprites(float s)
    {
        yield return new WaitForSeconds(s);

        // If perks are OFF, always end on Original
        if (!perksEnabled.Value) { ChangeSpriteClientRpc(""); yield break; }

        if (Type == UnitType.Tank && HasPerk<Perk_TankEntrenched>())
            ChangeSpriteClientRpc(SPR_TANK_ENTRENCHED);  // stay entrenched when stopped

        if (Type == UnitType.Jeep && HasPerk<Perk_DriveByShooting>())
            ChangeSpriteClientRpc("");                   // revert Jeep to Original when stopped

    }

    [ClientRpc]
    private void MoveUnitClientRpc(Vector3 targetPos)
    {
        if (LogControl.Debug_Lvl2)
            Debug.Log($"[Client] MoveUnitClientRpc => Lerp to {targetPos}");
        StartCoroutine(SmoothMoveRoutine(targetPos, 0.5f));
    }

    private IEnumerator SmoothMoveRoutine(Vector3 targetPos, float duration)
    {
        Vector3 startPos = transform.position;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            transform.position = Vector3.Lerp(startPos, targetPos, t);
            yield return null;
        }
        transform.position = targetPos;
    }

    // ---------------------------------------
    //        COMBAT & DAMAGE
    // ---------------------------------------
    [ServerRpc(RequireOwnership = false)]
    public void AttackUnitServerRpc(ulong targetNetworkObjectId)
    {
        if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(targetNetworkObjectId, out NetworkObject obj))
        {
            NetworkUnit target = obj.GetComponent<NetworkUnit>();
            if (target != null && IsAdjacentTo(target))
            {
                int dmg = CalculateDamage(target);
                target.TakeDamageServerRpc(dmg, gridPosition.Value);

                // Play attack sound effect using audiomanager
                //audiomanager.GetInstance().PlaySoundEffect(attackSFX); //old
                // PlaySfxClientRpc is now handled in private IEnumerator PlayAttackThenStrike(ulong targetId) 
               // PlaySfxClientRpc();

                //add visual effects here 
                // Trigger particle effect on all clients
                // Trigger particle effect on all clients This is now handled in private IEnumerator PlayAttackThenStrike(ulong targetId) 
                //PlayParticleEffectClientRpc();

                // -------- PERK HOOK ---------------------------------------
                foreach (var perk in GetComponents<PerkLogic>())     // generic
                    perk.OnAttack(target);
                // ----------------------------------------------------------

            }
        }
    }
    [ClientRpc]
    public void PlaySfxClientRpc()              
    {

        AudioManager.GetInstance().PlaySoundEffect(attackSFX);  
    }

    [ClientRpc]
    private void PlayParticleEffectClientRpc()
    {
        var ps = GetComponentInChildren<ParticleSystem>();
        if (ps == null) return;

        // 1) grab the transform and your sprite’s flip state
        var psT = ps.transform;
        bool flipped = GetComponentInChildren<SpriteRenderer>().flipX;

        // 2) reposition the PS on the other side of the turret
        float origX = Mathf.Abs(psT.localPosition.x);
        psT.localPosition = new Vector3(flipped ? -origX : origX,
                                        psT.localPosition.y,
                                        psT.localPosition.z);

        // 3) if your effect itself has a directional bias, flip its X scale
        var s = psT.localScale;
        psT.localScale = new Vector3(flipped ? -Mathf.Abs(s.x) : Mathf.Abs(s.x),
                                     s.y, s.z);

        // 4) play
        ps.Play();
    }
    [ServerRpc(RequireOwnership = false)]
    public void TakeDamageServerRpc(int dmg, Vector2Int attackerPos)
    {
        // Calculate defense value: each defense stack reduces damage by defenseBonus.
        int defenseValue = defenseStacks.Value * defenseBonus;
        // Effective damage is reduced by defenseValue, but ensure at least 1 damage is done.
        int mitigatedDamage = Mathf.Max(dmg - defenseValue, 1);

        // Apply only the mitigated damage.
        currentHP.Value -= mitigatedDamage;

        if (LogControl.Debug_Lvl2)
            Debug.Log($"[Server] Unit {unitID} took {mitigatedDamage} damage after mitigation (raw damage: {dmg}, defenseValue: {defenseValue}).");

        if (currentHP.Value > 0) return;

        currentHP.Value = 0;
        if (LogControl.Debug_Lvl2)
            Debug.Log($"[Server] Unit {unitID} died. Let attacker take my spot...");

        StartCoroutine(DelayedDespawn(attackerPos, true)); // ✅ Changed: added `true` to allow advance
    }

    private IEnumerator DelayedDespawn(Vector2Int attackerPos, bool allowAdvance) // ✅ Changed: added `allowAdvance`
    {
        yield return new WaitForSeconds(0.1f); // Allow UI to update

        Vector2Int defenderPos = gridPosition.Value;
        var attackerCell = GridManager.Instance.GetCell(attackerPos.x, attackerPos.y);

        if (allowAdvance && attackerCell != null && attackerCell.IsOccupied()) // ✅ Changed: gated by allowAdvance
        {
            var attacker = attackerCell.OccupyingUnit;
            Vector2Int diff = defenderPos - attackerPos;

            if (Mathf.Abs(diff.x) == 1 && diff.y == 0)
            {
                attacker.MoveUnitServerRpc(defenderPos, true);
            }
            TurnManager.Instance.CheckWinAfterMove(attacker.Owner, defenderPos);              
        }

        if (NetworkObject != null && NetworkObject.IsSpawned)   
            NetworkObject.Despawn();
    }

    // ---------------------------------------
    //        UTILS & HELPERS
    // ---------------------------------------
    private bool IsAdjacentTo(NetworkUnit other)
    {
        return Vector2Int.Distance(gridPosition.Value, other.gridPosition.Value) == 1;
    }

    private int CalculateDamage(NetworkUnit defender)
    {
        // We use the netvar "attackPower.Value" as the damage
        return attackPower.Value;
    }

    private bool IsValidMove(Vector2Int newPos)
    {
        if (!GridManager.Instance.IsValidPosition(newPos.x, newPos.y))
            return false;

        // Allow Jeep to move two cells
        if (Type == UnitType.Jeep)
            return Vector2Int.Distance(gridPosition.Value, newPos) <= 2;

        // Default behavior for other units
        return Vector2Int.Distance(gridPosition.Value, newPos) == 1;
    }



    //private int GetInitialHP()
    //{
    //    switch (Type)
    //    {
    //        case UnitType.Tank: return 12;
    //        case UnitType.Jeep: return 6;
    //        case UnitType.Soldier: return 3;
    //        default: return 0;
    //    }
    //}

    private int GetInitialAttackPower()
    {
        switch (Type)
        {
            case UnitType.Tank: return 5;
            case UnitType.Jeep: return 3;
            case UnitType.Soldier: return 1;
            default: return 0;
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void RequestParentServerRpc(string parentObjectName)
    {
        if (!IsServer) return;
        var newParent = GameObject.Find(parentObjectName)?.transform;
        if (newParent != null) transform.SetParent(newParent);
    }

    private void OnGridPositionChanged(Vector2Int oldPos, Vector2Int newPos)
    {
        //    Debug.Log($"[Client] gridPosition changed from {oldPos} to {newPos}");
        // We do NOT forcibly set transform here, because we let MoveUnitClientRpc handle the movement.
    }

    // --------------------------------------------------------------------
    // --- NEW SECTION: PERMANENT, STACKABLE TERRAIN BONUSES
    // --------------------------------------------------------------------
    /// <summary>
    ///  Called each time we land on a new cell. If that cell has 
    ///  AttackBonus, DefenseBonus, Healing, or ResourceGen, 
    ///  we apply it permanently (or one-time if healing).
    /// </summary>
    [ServerRpc(RequireOwnership = false)]
    private void ApplyTerrainBonusServerRpc()
    {
        var cell = GridManager.Instance.GetCell(gridPosition.Value.x, gridPosition.Value.y);
        if (cell == null) return;

        switch (cell.Terrain)
        {
            case TerrainType.DefenseBonus:
                // +1 defense stack => we’ll handle the logic in RecalcStats
                defenseStacks.Value++;
                RecalculateStats();
                TriggerBonusVFXClientRpc(TerrainType.DefenseBonus);
                break;

            case TerrainType.AttackBonus:
                attackStacks.Value++;
                RecalculateStats();
                TriggerBonusVFXClientRpc(TerrainType.AttackBonus);
                break;

            case TerrainType.Healing:
                // e.g. heal +20 each time
                int healing = 20;
                int newHP = currentHP.Value + healing;
                if (newHP > maxHP.Value) newHP = maxHP.Value;
                currentHP.Value = newHP;
                TriggerBonusVFXClientRpc(TerrainType.Healing);
                break;

            case TerrainType.ResourceGen:
                // e.g. +2 resources to the unit’s owner
                ResourceManager.Instance.AddResourcesServerRpc(Owner, 2);
                TriggerBonusVFXClientRpc(TerrainType.ResourceGen);
                break;

            default:
                // Normal => no effect
                break;
        }
        // After any bonus is applied
        UpdateBonusIcons(); 
    }

    /// <summary>
    ///  Recompute final MaxHP & AttackPower based on how many 
    ///  defenseStacks / attackStacks we’ve accumulated.
    ///  Then clamp currentHP if needed.
    /// </summary>
    private void RecalculateStats()
    {
        // Recalculate attack power based on attack stacks.
        int newAttack = baseAttackPower + (attackStacks.Value * attackBonus);

        // Set max HP to the constant MaxHP (which was set during initialization)
        maxHP.Value = MaxHP;
        attackPower.Value = newAttack;

        // Clamp current HP to not exceed the new MaxHP.
        if (currentHP.Value > MaxHP)
        {
            currentHP.Value = MaxHP;
        }
    }


    // --------------------------------------------------------------------
    // --- NEW: Just for visual feedback when you trigger a tile bonus
    // --------------------------------------------------------------------
    [ClientRpc]
    private void TriggerBonusVFXClientRpc(TerrainType terrain)
    {
        if (LogControl.Debug_Lvl2)
            Debug.Log($"[Client] Bonus triggered: {terrain} on unit {unitID}");
        // Optionally, spawn a particle effect or do animation
    }



    private void UpdateBonusIcons() // Updated!
    {
        // Clear existing icons
        foreach (Transform child in chevronContainer) Destroy(child.gameObject);
        foreach (Transform child in shieldContainer) Destroy(child.gameObject);

        // -------------------------------
        // ATTACK ICONS (stacked chevrons)
        // -------------------------------
        int ATTACK = Mathf.Min(attackStacks.Value, 9); // Cap at 9 = 3 gold chevrons
        if (ATTACK > 0)
        {
            int tier = ATTACK / 3;
            int count = ATTACK % 3;
            if (count == 0 && tier > 0) count = 3;

            Color c = Color.white;
            if (ATTACK >= 1 && ATTACK <= 3) c = Color.white;
            else if (ATTACK >= 4 && ATTACK <= 6) c = Color.red;
            else if (ATTACK >= 7) c = Color.yellow;

            for (int i = 0; i < count; i++)
            {
                GameObject icon = Instantiate(chevronPrefab, chevronContainer);
                icon.GetComponent<Image>().color = c;

                if (Owner == GamePlayer.Player2) // Flip the chevrons only for Player2
                {
                    RectTransform rt = icon.GetComponent<RectTransform>();
                    Vector3 s = rt.localScale;
                    rt.localScale = new Vector3(s.x * -1f, s.y, s.z); // New! Flip X only
                }
            }
        }

        // -------------------------------
        // DEFENSE ICONS (stacked shields)
        // -------------------------------
        int DEFENSE = Mathf.Min(defenseStacks.Value, 9); // Cap at 9 = 3 gold shields
        if (DEFENSE > 0)
        {
            int tier = DEFENSE / 3;
            int count = DEFENSE % 3;
            if (count == 0 && tier > 0) count = 3;


            Color dColor = Color.white;
            if (DEFENSE >= 1 && DEFENSE <= 3) dColor = Color.white;
            else if (DEFENSE >= 4 && DEFENSE <= 6) dColor = new Color(0.2f, 0.6f, 1f); // Blue
            else if (DEFENSE >= 7) dColor = Color.yellow;


            for (int i = 0; i < count; i++)
            {
                GameObject icon = Instantiate(shieldPrefab, shieldContainer);
                icon.GetComponent<Image>().color = dColor;

                //
            }
        }

        // Ensure icons always render above other UI
        chevronContainer.SetAsLastSibling();
        shieldContainer.SetAsLastSibling();

        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)chevronContainer);
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)shieldContainer);
    }

    // =============================================================
    //      GRENADE VFX   (called by any perk on this unit)
    // =============================================================
    // put this inside NetworkUnit (or wherever you had the old method)

    // one cached copy of each prefab per-client
    private static GameObject projectilePrefab;   // flying sprite
    private static GameObject explosionPrefab;    // burst on impact

    [ClientRpc]
    public void SpawnGrenadeVfxClientRpc(Vector2Int gridPos)
    {
        // lazy-load (only once per client)
        if (projectilePrefab == null)
            projectilePrefab = Resources.Load<GameObject>("Effects/GrenadeProjectile");
        if (explosionPrefab == null)
            explosionPrefab = Resources.Load<GameObject>("Effects/GrenadeExplosion");

        if (projectilePrefab == null || explosionPrefab == null) return;   // safety

        Vector3 start = transform.position;                                 // soldier origin
        Vector3 end = GridManager.Instance.GetWorldPosition(gridPos.x,
                                                              gridPos.y);  // landing cell

        // spawn the grenade sprite
        GameObject proj = Instantiate(projectilePrefab, start, Quaternion.identity);

        // give it an arc-tween; when it lands, spawn the explosion
        proj.AddComponent<GrenadeTween>()
            .Init(start, end,
                  height: 0.7f,        // arc height (tweak)
                  time: 0.7f,       // flight time (tweak)
                  onArrival: () => Instantiate(explosionPrefab,
                                               end,
                                               Quaternion.identity));
    }

    //  General-purpose projectile arc effect
    [ClientRpc]
    public void PlayArcEffectClientRpc(string projectileName, string explosionName, Vector3 start, Vector3 end)
    {
        GameObject proj = Resources.Load<GameObject>($"Effects/{projectileName}");
        GameObject boom = Resources.Load<GameObject>($"Effects/{explosionName}");

        if (proj == null || boom == null) return;

        GameObject obj = Instantiate(proj, start, Quaternion.identity);
        obj.AddComponent<GrenadeTween>().Init(start, end, 0.7f, 0.7f, () => {
            GameObject explosion = Instantiate(boom, end, Quaternion.identity);
            Destroy(explosion, 1.5f); // Adjust 1.5f to match your explosion VFX duration
            Destroy(obj);
        });
    }

       //  Local method to revert to original
    private Sprite originalSprite;

    // add near other fields
    private Coroutine _revertSpriteCo;

    [ClientRpc]
    public void ChangeSpriteClientRpc(string resourcePath, float revertAfterSeconds = -1f)
    {
        var sr = GetComponentInChildren<SpriteRenderer>();
        if (sr == null) return;

        if (_revertSpriteCo != null) { StopCoroutine(_revertSpriteCo); _revertSpriteCo = null; }

        if (string.IsNullOrEmpty(resourcePath)) { if (originalSprite) sr.sprite = originalSprite; return; }

        var newSprite = Resources.Load<Sprite>(resourcePath);
        if (newSprite) sr.sprite = newSprite;

        if (revertAfterSeconds > 0f && originalSprite)
            _revertSpriteCo = StartCoroutine(RevertAfter(revertAfterSeconds));
    }

    private IEnumerator RevertAfter(float s)
    {
        yield return new WaitForSeconds(s);
        var sr = GetComponentInChildren<SpriteRenderer>();
        if (sr && originalSprite) sr.sprite = originalSprite;
        _revertSpriteCo = null;
    }

    [ServerRpc(RequireOwnership = false)]
    public void SetPerksEnabledServerRpc(bool enabled, ServerRpcParams rpcParams = default) // New!
    {
        if (!IsServer) return;

        if (rpcParams.Receive.SenderClientId != OwnerClientId) return; // New! only the owner may toggle
        if (perksEnabled.Value == enabled) return;                     // New! no-op if unchanged

        perksEnabled.Value = enabled;
        ApplyPerksEnabledLocal(enabled);   // host local
        SetPerksEnabledClientRpc(enabled); // mirror to all clients
    }


    [ClientRpc]
    private void SetPerksEnabledClientRpc(bool enabled)
    {
        ApplyPerksEnabledLocal(enabled);
    }

    private void ApplyPerksEnabledLocal(bool enabled)
    {
        if (perksRoot)
            perksRoot.gameObject.SetActive(enabled);
        else if (_perksCache != null)
            foreach (var p in _perksCache) if (p) p.gameObject.SetActive(enabled);

        if (!enabled) ChangeSpriteClientRpc(""); // revert to original sprite if disabling
    }

    // ==============================
    // Defense stack helpers  // New!
    // ==============================

    // Simple getter if you want one from other scripts (optional)  // New!
    public int GetDefenseStacks() => defenseStacks.Value; // New!

    // Server-side add (will route to server if called on a client)  // New!
    public void AddDefenseStacksServer(int amount) // New!
    {                                              // New!
        if (!IsServer) { AddDefenseStacksServerRpc(amount); return; } // New!
        if (amount <= 0) return;                                      // New!
        defenseStacks.Value += amount;                                // New!
                                                                      // No need to call UpdateBonusIcons() here; clients update via OnValueChanged. // New!
    }                                              // New!

    // Server-side remove (will route to server if called on a client) // New!
    public void RemoveDefenseStacksServer(int amount) // New!
    {                                                 // New!
        if (!IsServer) { RemoveDefenseStacksServerRpc(amount); return; } // New!
        if (amount <= 0) return;                                         // New!
        defenseStacks.Value = Mathf.Max(0, defenseStacks.Value - amount); // New!
    }                                                 // New!

    [ServerRpc(RequireOwnership = false)]
    private void AddDefenseStacksServerRpc(int amount) // New!
    {                                                  // New!
        AddDefenseStacksServer(amount);                // New!
    }                                                  // New!

    [ServerRpc(RequireOwnership = false)]
    private void RemoveDefenseStacksServerRpc(int amount) // New!
    {                                                     // New!
        RemoveDefenseStacksServer(amount);                // New!
    }                                                     // New!
                                                          // --- Entrenched perk defense tracking (server-side) --------------------- // New!
    private NetworkVariable<int> entrenchedPerkDefense = new NetworkVariable<int>(0); // 0/1 // New!

    public void ApplyEntrenchedDefenseServer(bool enable) // New!
    {                                                     // New!
        if (!IsServer) { ApplyEntrenchedDefenseServerRpc(enable); return; } // New!

        // Only Tanks with the Entrenched perk participate                     // New!
        if (Type != UnitType.Tank) return;                                     // New!
        var perk = GetComponentInChildren<Perk_TankEntrenched>(true);          // New!
        if (perk == null) return;                                              // New!

        if (enable && entrenchedPerkDefense.Value == 0)                        // New!
        {                                                                      // New!
            AddDefenseStacksServer(1);                                         // New!
            entrenchedPerkDefense.Value = 1;                                   // New!
        }                                                                      // New!
        else if (!enable && entrenchedPerkDefense.Value == 1)                  // New!
        {                                                                      // New!
            RemoveDefenseStacksServer(1);                                      // New!
            entrenchedPerkDefense.Value = 0;                                   // New!
        }                                                                      // New!
    }                                                     // New!

    [ServerRpc(RequireOwnership = false)]
    private void ApplyEntrenchedDefenseServerRpc(bool enable) // New!
    {                                                         // New!
        ApplyEntrenchedDefenseServer(enable);                 // New!
    }                                                         // New!

    [ClientRpc]
    public void PlayDriveByMuzzleFlashClientRpc()
    {
        var root = transform;
        var image = root.Find("Image");
        var lt = image ? image.Find("LeftGunMuzzle") : root.Find("LeftGunMuzzle");
        var rt = image ? image.Find("RightGunMuzzle") : root.Find("RightGunMuzzle");

        var lp = lt ? lt.GetComponent<ParticleSystem>() : null;
        var rp = rt ? rt.GetComponent<ParticleSystem>() : null;

        if (lp != null) { lp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); lp.Play(); }
        if (rp != null) { rp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); rp.Play(); }
    }
    // New!

}