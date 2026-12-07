using BepInEx;
using BepInEx.Bootstrap;
using DiscordIPC.Internal;
using UnityEngine;

[DefaultExecutionOrder(-30000)]
internal sealed class PlayerEmotes : MonoBehaviour
{
    private readonly List<Emote> Emotes = [];
    private static string Folder => Path.Combine(Paths.PluginPath, "Emotes");
    private bool Playing => active != null;
    private BodyScript body;
    private Emote active;
    private Dictionary<string, Track> activeTracks;
    private Emote lastEmote;
    private WeaponPreset hiddenWeapon;
    private int hiddenWeaponSlot;
    private float elapsed;
    private float bindFacing;
    private bool menu;
    private EmoteMenu menuView;
    private BodyScript menuBody;
    private float menuOpenedAt;
    private int menuInputFrame = -1;
    private int helpMouseFrame = -1;
    private bool helpMouseCaptured;
    private Vector3 menuAimPosition;
    private static PlayerEmotes instance;
    private int page;
    private int selected = -1;
    private CursorLockMode cursorLock;
    private bool cursorVisible;
    private int filesFound;
    private int filesRejected;
    private Dictionary<string, (DateTime Modified, long Length)>? libraryFiles;
    private float nextLibraryScanAt;

    private static readonly Dictionary<string, Dictionary<string, RigBone>> armRest = LoadArmRest();

    private static readonly string[] cancelActions =
    [
        "MoveLeft", "MoveRight", "MoveUp", "MoveDown", "Jump", "Fire", "Levitate", "Reload", "Kick", "Ragdoll",
        "Switch1", "Switch2", "Switch3", "Unarmed", "Use", "PickUp", "EnterVehicle", "Restart"
    ];

    private readonly List<Bone> bones = [];
    private readonly Dictionary<string, Bone> byId = new();
    private readonly Dictionary<Rigidbody2D, bool> physics = new(); 
    private readonly Dictionary<LimbScript, bool> limbs = new();
    private readonly Dictionary<Animator, bool> animators = new();

    private sealed class Bone
    {
        public string id;
        public Transform target;
        public Vector3 position;
        public Quaternion rotation;
        public Bone parent;
        public Vector3 pivot;
        public Vector3 rest;
        public Quaternion restRotation;
        public bool applied;
    }

    void Start()
    {
        if (Chainloader.PluginInfos.ContainsKey("pan4ur.gunsaw.emotes"))
        {
            enabled = false;
            return;
        }

        instance = this;
    }

    static Dictionary<string, Dictionary<string, RigBone>> LoadArmRest()
    {
        using var stream = typeof(PlayerEmotes).Assembly.GetManifestResourceStream("GunsawMultiplayer.Emotes.ArmPoses.json");
        if (stream == null) return new();
        using var reader = new StreamReader(stream);
        var poses = (Dictionary<string, object>)MiniJson.Deserialize(reader.ReadToEnd(), maxDepth: 31, strict: true);
        return poses.ToDictionary(p => p.Key, p => ((Dictionary<string, object>)p.Value).ToDictionary(b => b.Key, b =>
        {
            var bone = (Dictionary<string, object>)b.Value;
            return new RigBone { x = Convert.ToSingle(bone["x"]), y = Convert.ToSingle(bone["y"]), angle = Convert.ToSingle(bone["angle"]) };
        }));
    }

    private void Reload()
    {
        nextLibraryScanAt = Time.unscaledTime + 1f;
        var files = new Dictionary<string, (DateTime Modified, long Length)>(StringComparer.Ordinal);
        try
        {
            var folder = Directory.CreateDirectory(Folder);
            foreach (var file in folder.EnumerateFiles("*.json"))
                if (!file.Name.StartsWith("_", StringComparison.Ordinal))
                    files.Add(file.Name, (file.LastWriteTimeUtc, file.Length));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (libraryFiles != null) return;
            GunsawMultiplayerPlugin.LogInfo($"Cannot read emote folder: {e.Message}");
            files.Clear();
        }

        if (libraryFiles != null && files.Count == libraryFiles.Count &&
            files.All(pair => libraryFiles.TryGetValue(pair.Key, out var version) && version == pair.Value))
            return;
        libraryFiles = files;

        const string presetPrefix = "GunsawMultiplayer.Emotes.Presets.";
        var library = new SortedDictionary<string, Emote>(StringComparer.Ordinal);
        filesFound = 0;
        filesRejected = 0;
        var assembly = typeof(PlayerEmotes).Assembly;
        foreach (var resource in assembly.GetManifestResourceNames().Where(name => name.StartsWith(presetPrefix, StringComparison.Ordinal)))
        {
            Load(library, resource.Substring(presetPrefix.Length), () =>
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(resource));
                return reader.ReadToEnd();
            });
        }

        foreach (var name in files.Keys)
        {
            Load(library, name, () =>
            {
                var path = Path.Combine(Folder, name);
                if (new FileInfo(path).Length > 2 * 1024 * 1024)
                    throw new InvalidDataException("File exceeds 2 MB");
                return File.ReadAllText(path);
            });
        }

        Emotes.Clear();
        Emotes.AddRange(library.Values);
        if (lastEmote != null)
            library.TryGetValue(lastEmote.SourceFile, out lastEmote);
        ChangePage(0);
    }

    private void Load(SortedDictionary<string, Emote> library, string name, Func<string> read)
    {
        filesFound++;
        try
        {
            var emote = Emote.Parse(read());
            emote.SourceFile = name;
            library[name] = emote;
        }
        catch (Exception e)
        {
            filesRejected++;
            GunsawMultiplayerPlugin.LogInfo($"Emote {name}: {e.Message}");
        }
    }

    private static bool Available(BodyScript value) => value && value.isAlive &&
                                                       value.controlState == BodyScript.RagdollState.FullControl && !value.inVehicle &&
                                                       !value.isClimbing && value.grounded && !PropHuntSystem.IsProp(value) &&
                                                       !PlayerCarrySystem.IsLocalCarrier && !PlayerCarrySystem.IsLocalTarget &&
                                                       (!value.weapon || !value.weapon.isReloading);

    private static bool InputBlocked => Time.timeScale < 0.01f || (GameManager.main && GameManager.main.paused) ||
                                        !Application.isFocused || MultiplayerLobbyUi.IsOpenInGame || MultiplayerHud.IsTyping ||
                                        (MultiplayerHud.Instance != null && MultiplayerHud.Instance.ChatOpen) ||
                                        Controls.IsTextInputSelected || PaperNoteMenu.BlocksInput || GraffitiSystem.IsPickerOpen ||
                                        GraffitiSystem.IsPlacementPreview || LocalPlayerReplication.IsSpectating || PropHuntSystem.BlocksInput ||
                                        LogicTickService.HudCapturesInput;

    private bool ActionPressed()
    {
        var player = PlayerScript.player;
        return player && player.keys != null &&
               cancelActions.Any(action => player.keys.TryGetValue(action, out var key) &&
                   (key != KeyCode.Mouse0 || helpMouseFrame != Time.frameCount) && Input.GetKey(key));
    }

    private void Update()
    {
        var overHelp = menu && menuView != null && menuView.IsHelpHovered;
        if (overHelp && Input.GetMouseButtonDown(0)) helpMouseCaptured = true;
        if (helpMouseCaptured)
        {
            helpMouseFrame = Time.frameCount;
            if (!Input.GetMouseButton(0)) helpMouseCaptured = false;
        }

        var inputBlocked = InputBlocked;
        var playerBody = PlayerScript.player ? PlayerScript.player.bodyScript : null;
        var emoteKey = Controls.keys[Controls.EMOTES];
        if (Playing && (playerBody != body || !Available(body) || inputBlocked ||
                        Input.GetKeyDown(KeyCode.Escape) || ActionPressed() ||
                        limbs.Keys.Any(l => !l || l.dismembered))) Stop();
        if (menu && (playerBody != menuBody || ActionPressed() || inputBlocked ||
                     !Available(playerBody) || Input.GetKeyDown(KeyCode.Escape))) CloseMenu();
        if (!inputBlocked && Available(playerBody) && !ActionPressed() &&
            Input.GetKeyDown(emoteKey))
        {
            Stop();
            Reload();
            menu = true;
            menuBody = playerBody;
            var crosshair = PlayerScript.player.crosshair;
            menuAimPosition = crosshair != null ? crosshair.position : Input.mousePosition;
            menuOpenedAt = Time.unscaledTime;
            selected = -1;
            if (!menuView) menuView = gameObject.AddComponent<EmoteMenu>();
            cursorLock = Cursor.lockState;
            cursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (menu)
        {
            var released = Input.GetKeyUp(emoteKey);
            if (!released && Time.unscaledTime >= nextLibraryScanAt)
                Reload();
            menuInputFrame = Time.frameCount;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            int direction = (Input.GetKeyDown(KeyCode.RightArrow) ? 1 : 0) -
                            (Input.GetKeyDown(KeyCode.LeftArrow) ? 1 : 0);
            if (Input.mouseScrollDelta.y != 0) direction -= Math.Sign(Input.mouseScrollDelta.y);
            ChangePage(direction);
            var usingHelp = overHelp || helpMouseFrame == Time.frameCount;
            if (usingHelp) selected = -1;
            else SelectAtMouse();
            if (released)
            {
                var choice = usingHelp ? null : MenuChoice(Time.unscaledTime - menuOpenedAt);
                CloseMenu();
                if (choice != null) Play(choice);
            }
            if (menu) menuView.Show(Emotes, page, selected, filesFound, filesRejected);
        }
    }

    Emote MenuChoice(float heldTime)
    {
        return heldTime < 0.2f ? lastEmote : selected >= 0 && selected < Emotes.Count ? Emotes[selected] : null;
    }

    internal static bool CapturesMenuInput => instance && instance.isActiveAndEnabled &&
                                              (instance.menu || instance.menuInputFrame == Time.frameCount);

    internal static bool CapturesHelpClick => instance && instance.isActiveAndEnabled &&
                                              instance.helpMouseFrame == Time.frameCount;

    internal static bool HoldsAim(BodyScript value) => CapturesMenuInput && instance.menuBody == value;

    internal static Vector3 AimMousePosition()
    {
        var player = PlayerScript.player;
        return player != null && HoldsAim(player.bodyScript) ? instance.menuAimPosition : Input.mousePosition;
    }

    private void ChangePage(int direction)
    {
        page = Mathf.Clamp(page + direction, 0, Math.Max(0, (Emotes.Count - 1) / EmoteMenu.PageSize));
    }

    private void SelectAtMouse()
    {
        var delta = new Vector2(Input.mousePosition.x - Screen.width / 2f, Screen.height / 2f - Input.mousePosition.y);
        selected = -1;
        if (delta.magnitude < 48) return;
        var angle = Mathf.Atan2(delta.y, delta.x) + Mathf.PI / 2;
        if (angle < 0) angle += 2 * Mathf.PI;
        var slot = Mathf.FloorToInt((angle + Mathf.PI / 8) / (Mathf.PI / 4)) % EmoteMenu.PageSize;
        var index = page * EmoteMenu.PageSize + slot;
        if (index < Emotes.Count) selected = index;
    }

    private void CloseMenu()
    {
        if (!menu) return;
        menu = false;
        if (menuView) menuView.Hide();
        Cursor.lockState = cursorLock;
        Cursor.visible = cursorVisible;
    }

    private void Add(string id, Transform target)
    {
        if (!target || bones.Any(b => b.target == target)) return;
        var joint = target.GetComponent<HingeJoint2D>();
        var bone = new Bone
        {
            id = id, target = target, position = target.localPosition, rotation = target.localRotation,
            pivot = joint ? (Vector3)joint.anchor : Vector3.zero
        };
        bones.Add(bone);
        byId.Add(id, bone);
    }

    private static Vector3 Pivot(Bone bone) => bone.target.TransformPoint(bone.pivot);

    private void Bind(BodyScript value, bool preserveTail = false, string basePose = "pistol")
    {
        bones.Clear();
        byId.Clear();
        for (var i = 0; i < value.limbs.Count; i++)
            if (value.limbs[i] && !value.limbs[i].dismembered)
                Add("limb." + i, value.limbs[i].transform);
        Add("weapon", value.gunTransform);
        Add("arms", value.Arms);
        if (!preserveTail && value.tails != null)
            for (var i = 0; i < value.tails.Length; i++)
            {
                if (!value.tails[i]) continue;
                var segments = value.tails[i].GetComponentsInChildren<Rigidbody2D>(true);
                for (var j = 0; j < segments.Length; j++) Add("tail." + i + "." + j, segments[j].transform);
            }

        foreach (var bone in bones)
        {
            var joint = bone.target.GetComponent<HingeJoint2D>();
            var connected = joint && joint.connectedBody ? joint.connectedBody.transform : null;
            bone.parent = bones.FirstOrDefault(b => b != bone && b.target == connected);
            if (bone.parent == null)
            {
                var parent = bone.target.parent;
                while (parent && bone.parent == null)
                {
                    bone.parent = bones.FirstOrDefault(b => b != bone && b.target == parent);
                    parent = parent.parent;
                }
            }

            var customJoint = bone.target.GetComponent<CustJoint>();
            if (customJoint && customJoint.transConnect)
                bone.parent = bones.FirstOrDefault(b => b.target == customJoint.transConnect);
            string parentId = bone.id == "arms" ? "limb.1" : bone.id == "weapon" || bone.id == "limb.2" || bone.id == "limb.5" ? "arms" : null;
            if (parentId != null && byId.TryGetValue(parentId, out var mapped)) bone.parent = mapped;
            var frameRotation = bone.parent == null ? value.transform.rotation : bone.parent.target.rotation;
            var framePosition = bone.parent == null ? value.transform.position : Pivot(bone.parent);
            bone.rest = Quaternion.Inverse(frameRotation) * (Pivot(bone) - framePosition);
            bone.restRotation = Quaternion.Inverse(frameRotation) * bone.target.rotation;
            if (armRest.TryGetValue(basePose, out var stance) && stance.TryGetValue(bone.id, out var reference))
            {
                float facing = value.isRight ? 1 : -1;
                bone.rest = new Vector3(reference.x * facing, reference.y) * value.characterScale;
                bone.restRotation = Quaternion.Euler(0, 0, reference.angle * facing);
            }
        }
    }

    private void Play(Emote emote)
    {
        Stop();
        var value = PlayerScript.player ? PlayerScript.player.bodyScript : null;
        if (!Available(value)) return;
        body = value;
        bindFacing = body.isRight ? 1 : -1;
        var stance = body.unarmed || !body.weapon || !body.weapon.stats
            ? "unarmed"
            : body.weapon.stats.slot == 0 ? "pistol" : "rifle";
        var (basePose, tracks) = emote.ForArmStance(stance);
        var hideWeapon = emote.hideWeapon || basePose == "unarmed";
        Bind(body, emote.preserveTail, basePose);
        if (hideWeapon && !body.unarmed && body.weapon && body.weapon.stats)
        {
            hiddenWeapon = body.weapon.stats;
            hiddenWeaponSlot = body.currentWeapon;
            if (hiddenWeaponSlot >= 0 && hiddenWeaponSlot < body.weaponAmmos.Count)
                body.weaponAmmos[hiddenWeaponSlot] = body.weapon.ammo;
            body.ChangeToUnarmed();
        }

        foreach (var animator in new[] { body.BodyAnimator, body.ArmsAnimator }.Where(a => a).Distinct())
        {
            animators.Add(animator, animator.enabled);
            animator.enabled = false;
        }

        foreach (var limb in body.limbs.Where(l => l && !l.dismembered))
        {
            limbs.Add(limb, limb.animated);
            limb.animated = false;
            Freeze(limb.rb);
        }

        foreach (var bone in bones.Where(b => b.id.StartsWith("tail.", StringComparison.Ordinal)))
            Freeze(bone.target.GetComponent<Rigidbody2D>());
        Freeze(body.gunTransform ? body.gunTransform.GetComponent<Rigidbody2D>() : null);
        activeTracks = tracks.Where(track => !hideWeapon || track.bone != "weapon").ToDictionary(track => track.bone);
        foreach (var track in activeTracks.Values)
            if (!byId.ContainsKey(track.bone) && !(emote.preserveTail && track.bone.StartsWith("tail.", StringComparison.Ordinal)))
                GunsawMultiplayerPlugin.LogInfo("Emote bone unavailable on this character: " + track.bone);
        active = emote;
        lastEmote = emote;
        elapsed = 0;
    }

    private void Freeze(Rigidbody2D rb)
    {
        if (!rb || rb == body.rb || physics.ContainsKey(rb)) return;
        physics.Add(rb, rb.simulated);
        rb.simulated = false;
    }

    internal static void ApplyLocalPose()
    {
        if (instance && instance.isActiveAndEnabled)
            instance.TickPlayback();
    }

    private void TickPlayback()
    {
        if (menu)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (!Playing) return;
        if (!Available(body) || body != PlayerScript.player?.bodyScript)
        {
            Stop();
            return;
        }

        elapsed += Time.deltaTime;
        if (!active.loop && elapsed > active.duration)
        {
            Stop();
            return;
        }

        Apply(active.loop ? elapsed % active.duration : elapsed);
    }

    private void Apply(float time)
    {
        if (!Playing || !body) return;
        foreach (var bone in bones) bone.applied = false;
        foreach (var bone in bones) ApplyBone(bone, time);
    }

    private void ApplyBone(Bone bone, float time)
    {
        if (bone.applied || !bone.target) return;
        bone.applied = true;
        if (bone.parent != null) ApplyBone(bone.parent, time);
        var frameRotation = bone.parent == null ? body.transform.rotation : bone.parent.target.rotation;
        var framePosition = bone.parent == null ? body.transform.position : Pivot(bone.parent);
        var key = activeTracks.TryGetValue(bone.id, out var track) ? track.Sample(time) : new Key();
        float facing = body.isRight ? 1 : -1;
        float reflection = facing * bindFacing;
        var rest = bone.rest;
        rest.x *= reflection;
        var restRotation = reflection > 0 ? bone.restRotation : Quaternion.Inverse(bone.restRotation);
        bone.target.rotation = bone.id == "limb.0" && !active.lockHeadAngle
            ? Quaternion.Euler(0, 0, body.limbs[0].bonusRot)
            : frameRotation * restRotation * Quaternion.Euler(0, 0, key.angle * facing);
        var pivot = framePosition + frameRotation * (rest + new Vector3(key.x * facing, key.y) * body.characterScale);
        bone.target.position += pivot - Pivot(bone);
    }

    private void Stop()
    {
        var recover = body && body.isAlive && body.controlState == BodyScript.RagdollState.FullControl &&
                       !limbs.Keys.Any(l => l && l.dismembered);
        active = null;
        activeTracks = null;
        foreach (var bone in bones)
            if (recover && bone.target)
            {
                bone.target.localPosition = bone.position;
                bone.target.localRotation = bone.rotation;
            }

        foreach (var item in limbs)
            if (item.Key)
                item.Key.animated = item.Value;
        foreach (var item in physics)
        {
            if (!item.Key) continue;
            bool nativeLimb = limbs.Keys.Any(l => l && l.rb == item.Key) ||
                              (body && item.Key.transform == body.gunTransform);
            if (recover || !nativeLimb) item.Key.simulated = item.Value;
        }

        foreach (var item in animators)
            if (item.Key)
                item.Key.enabled = item.Value;
        if (hiddenWeapon && body && body.isAlive && body.unarmed && hiddenWeaponSlot >= 0 && body.currentWeapon == hiddenWeaponSlot &&
            hiddenWeaponSlot < body.weapons.Count && body.weapons[hiddenWeaponSlot] == hiddenWeapon)
            body.ChangeWeapon(hiddenWeaponSlot);
        hiddenWeapon = null;
        limbs.Clear();
        physics.Clear();
        animators.Clear();
        bones.Clear();
        byId.Clear();
        body = null;
    }

    private void OnDisable()
    {
        CloseMenu();
        Stop();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void OnApplicationFocus(bool focus)
    {
        if (!focus)
        {
            CloseMenu();
            Stop();
        }
    }
}
