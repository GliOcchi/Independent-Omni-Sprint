// Authored test doubles: no Unity or RoR2 implementation is executed by this verifier.
using System;
using System.Linq;
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Vector3
    {
        public float x, y, z;
        public float sqrMagnitude => x * x + y * y + z * z;
        public Vector3 normalized { get { float length = MathF.Sqrt(sqrMagnitude); return length > 0 ? new Vector3 { x = x / length, y = y / length, z = z / length } : default; } }
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
    }
    public static class Time { public static float fixedTime; }
    public class Object
    {
        public static implicit operator bool(Object value) => value != null;
    }
}
namespace EntityStates
{
    public class EntityState { }
    public class GenericCharacterMain : EntityState { }
    public class Idle : EntityState { }
}
namespace RoR2
{
    public struct ActivationState { public Type stateType; }
    public sealed class CharacterBody : UnityEngine.Object
    {
        [Flags] public enum BodyFlags { SprintAnyDirection = 32 }
        public BodyFlags bodyFlags;
        public int bodyIndex;
        public string name = "TestBody";
        public bool isRemoteOp, Flying;
        public HealthComponent healthComponent;
        public bool CheckHandlingConfig(BodyHandlingOption _, bool fallback) => Flying;
        public readonly List<object> Components = new List<object>();
        public object gameObject => this;
        public SkillLocator skillLocator;
        public InputBankTest inputBank;
        public event Action<GenericSkill> onSkillActivatedAuthority;
        public int SubscriberCount => onSkillActivatedAuthority?.GetInvocationList().Length ?? 0;
        public void Activate(GenericSkill slot) => onSkillActivatedAuthority?.Invoke(slot);
        public T[] GetComponents<T>() => Components.OfType<T>().ToArray();
    }
    public enum BodyHandlingOption { AllowFlyingControls }
    public static class BodyCatalog { public static string GetBodyName(int _) => "TestBody"; }
    public sealed class HealthComponent : UnityEngine.Object { public bool alive = true; }
    public sealed class CharacterMaster : UnityEngine.Object { public CharacterBody Body; public CharacterBody GetBody() => Body; }
    public sealed class PlayerCharacterMasterController : UnityEngine.Object
    { public CharacterMaster master; public NetworkUser networkUser; public bool hasEffectiveAuthority = true; }
    public sealed class NetworkUser : UnityEngine.Object { public LocalUser localUser; public CameraRigController cameraRigController; }
    public sealed class LocalUser
    {
        public bool isUIFocused;
        public UI.UIInputPassthrough Passthrough;
        public int PassthroughReads;
        public UI.UIInputPassthrough GetUIPassthrough() { PassthroughReads++; return Passthrough; }
    }
    public sealed class CameraRigController : UnityEngine.Object { public bool isControlAllowed = true; }
    public sealed class EntityStateMachine : UnityEngine.Object
    {
        public string Name;
        public EntityStates.EntityState state;
        public bool Main = true, Pending;
        public bool IsInMainState() => Main;
        public bool HasPendingState() => Pending;
        public static EntityStateMachine FindByCustomName(object gameObject, string name) =>
            ((CharacterBody)gameObject).Components.OfType<EntityStateMachine>().FirstOrDefault(m => m.Name == name);
    }
    public sealed class GenericSkill : UnityEngine.Object
    {
        public Skills.SkillDef skillDef;
        public EntityStateMachine stateMachine;
        public bool Ready = true;
        public bool IsReady() => Ready;
    }
    public sealed class InputBankTest : UnityEngine.Object
    {
        public UnityEngine.Vector3 moveVector, aimDirection;
        public struct ButtonState { public bool down, hasPressBeenClaimed; }
        public ButtonState skill1, skill2, skill3, skill4;
    }
    public sealed class SkillLocator : UnityEngine.Object
    { public GenericSkill primary, secondary, utility, special; }
    public static class SkillCatalog { public static Skills.SkillDef[] allSkillDefs = Array.Empty<Skills.SkillDef>(); }
}
namespace RoR2.UI
{
    public sealed class UIInputPassthrough : UnityEngine.Object { public bool OnlyAllowMovement = true; }
}
namespace RoR2.Skills
{
    public sealed class SkillDef : UnityEngine.Object
    {
        public bool cancelSprintingOnActivation, canceledFromSprinting, forceSprintDuringState, mustKeyPress;
        public RoR2.ActivationState activationState;
        public ref RoR2.ActivationState GetActivationState(RoR2.GenericSkill _) => ref activationState;
    }
}
namespace IndependentOmniSprint
{
    internal sealed class Setting<T> { internal T Item; internal T Value => Item; }
    internal sealed class SprintSettings
    {
        internal int Revision;
        internal string[] BlockRules = Array.Empty<string>();
        internal Setting<float> ResumeDelay = new Setting<float> { Item = .15f };
        internal Setting<bool> Enabled = new Setting<bool> { Item = true };
        internal Setting<bool> RememberToggle = new Setting<bool> { Item = true };
        internal Setting<bool> ToggleStartsOn = new Setting<bool>();
        internal Setting<bool> Diagnostics = new Setting<bool>();
        internal Setting<bool> Omnidirectional = new Setting<bool> { Item = true };
        internal Setting<bool> AllowManualSkillCancel = new Setting<bool> { Item = true };
        internal float MinimumMovementSquared = .55f * .55f;
        internal SprintMode Mode = SprintMode.Automatic;
        internal int ModeReads = 0;
        internal SprintMode ModeFor(string _) { ModeReads++; return Mode; }
    }
    internal static class KnownBodyRules
    {
        internal static bool Shield;
        internal static bool Watch;
        internal static bool EnforcerShieldActive(RoR2.CharacterBody _) => Shield;
        internal static bool WatchActive(RoR2.CharacterBody _) => Watch;
    }
}
namespace HunkMod.SkillStates.Hunk
{ public class SteadyAim : EntityStates.EntityState { } }
