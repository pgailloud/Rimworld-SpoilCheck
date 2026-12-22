using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace SpoilCheck.Core
{
    public enum SecretCategory
    {
        Discovery = 0,
        Exploit = 1,
        Interaction = 2
    }

    public enum ObservationLevel
    {
        Panoramic = 0,
        Normal = 1,
        Close = 2,
        Attentive = 3,
        Inspection = 4
    }

    [Flags]
    public enum ObservationFlags
    {
        None = 0,
        Systematic = 1 << 0,
        UnfoggedZone = 1 << 1,
        ColonistInvolved = 1 << 2,
        ColonyWitness = 1 << 3,
        DirectObservation = 1 << 4,
        Inspection = 1 << 5,
        CustomPredicate = 1 << 6
    }

    public enum ConditionCombineMode
    {
        AllOf = 0,
        AnyOf = 1
    }

    public enum SnarkLevel
    {
        Ruthless = 0,
        Mysterious = 1,
        Compassionate = 2,
        Generous = 3
    }

    public enum SecretDisplayState
    {
        Hidden = 0,
        HintObtained = 1,
        Discovered = 2,
        Spoiled = 3,
        SpoiledAndEncountered = 4
    }

    public enum FloatDisplayMode
    {
        Raw = 0,
        PercentRatio = 1,
        PercentDirect = 2,
        Multiplier = 3
    }

    public sealed class SecretDefinition
    {
        public string Id;
        public SecretCategory Category = SecretCategory.Discovery;
        public string OwnerModPackageId;
        public string OwnerModName;
        public List<string> RelatedModPackageIds = new List<string>();
        public List<string> RequiredModPackageIds = new List<string>();
        public List<string> AnyRequiredModPackageIds = new List<string>();

        public string TitleKey;
        public string HintKey;
        public string RevealKey;

        // Optional literal fallbacks if a mod didn't ship Keyed strings for a fallback locale
        public string FallbackTitle;
        public string FallbackHint;
        public string FallbackReveal;

        public ObservationFlags PrerequisiteFlags = ObservationFlags.None;
        public ObservationFlags ObservationFlags = ObservationFlags.UnfoggedZone | ObservationFlags.DirectObservation;
        public ConditionCombineMode CombineMode = ConditionCombineMode.AllOf;
        public ObservationLevel ObservationLevel = ObservationLevel.Normal;
        public float AttentiveDurationSeconds = 1.5f;
        public bool AttentiveCumulative = false;
        public bool ObservableAfterAction = false;
        public bool AllowMissedOpportunityLetter = true;
        public List<string> LinkedOptionIds = new List<string>();

        public string GetTranslatedTitle()
        {
            if (!string.IsNullOrEmpty(TitleKey) && TitleKey.CanTranslate())
                return TitleKey.Translate().Resolve();
            return !string.IsNullOrEmpty(FallbackTitle) ? FallbackTitle : Id;
        }

        public string GetTranslatedHint()
        {
            if (!string.IsNullOrEmpty(HintKey) && HintKey.CanTranslate())
                return HintKey.Translate().Resolve();
            return !string.IsNullOrEmpty(FallbackHint) ? FallbackHint : string.Empty;
        }

        public string GetTranslatedReveal()
        {
            if (!string.IsNullOrEmpty(RevealKey) && RevealKey.CanTranslate())
                return RevealKey.Translate().Resolve();
            return !string.IsNullOrEmpty(FallbackReveal) ? FallbackReveal : string.Empty;
        }
    }

    public sealed class SecretRecord : IExposable
    {
        public string SecretId;
        public bool HintUnlocked;
        public bool VoluntarilySpoiled;
        public bool NaturallyDiscovered;
        public bool EncounteredInGame;
        public long FirstEncounterAbsTicks = -1;
        public string FirstEncounterDateLabel;
        public string PhotoId;
        public bool Unread;

        public SecretDisplayState DisplayState
        {
            get
            {
                if (NaturallyDiscovered)
                    return SecretDisplayState.Discovered;
                if (VoluntarilySpoiled)
                    return EncounteredInGame ? SecretDisplayState.SpoiledAndEncountered : SecretDisplayState.Spoiled;
                if (HintUnlocked)
                    return SecretDisplayState.HintObtained;
                return SecretDisplayState.Hidden;
            }
        }

        public bool IsKnownForOptions => NaturallyDiscovered || VoluntarilySpoiled;
        public bool CanReadHint => HintUnlocked || NaturallyDiscovered || VoluntarilySpoiled;
        public bool CanReadReveal => NaturallyDiscovered || VoluntarilySpoiled;

        public SecretRecord Clone()
        {
            return new SecretRecord
            {
                SecretId = SecretId,
                HintUnlocked = HintUnlocked,
                VoluntarilySpoiled = VoluntarilySpoiled,
                NaturallyDiscovered = NaturallyDiscovered,
                EncounteredInGame = EncounteredInGame,
                FirstEncounterAbsTicks = FirstEncounterAbsTicks,
                FirstEncounterDateLabel = FirstEncounterDateLabel,
                PhotoId = PhotoId,
                Unread = Unread
            };
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref SecretId, "secretId");
            Scribe_Values.Look(ref HintUnlocked, "hintUnlocked", false);
            Scribe_Values.Look(ref VoluntarilySpoiled, "voluntarilySpoiled", false);
            Scribe_Values.Look(ref NaturallyDiscovered, "naturallyDiscovered", false);
            Scribe_Values.Look(ref EncounteredInGame, "encounteredInGame", false);
            Scribe_Values.Look(ref FirstEncounterAbsTicks, "firstEncounterAbsTicks", -1L);
            Scribe_Values.Look(ref FirstEncounterDateLabel, "firstEncounterDateLabel");
            Scribe_Values.Look(ref PhotoId, "photoId");
            Scribe_Values.Look(ref Unread, "unread", false);
        }
    }

    public sealed class SecretOptionValueEntry : IExposable
    {
        public string OptionId;
        public string SerializedValue;

        public void ExposeData()
        {
            Scribe_Values.Look(ref OptionId, "optionId");
            Scribe_Values.Look(ref SerializedValue, "serializedValue");
        }
    }

    public sealed class SecretProfile : IExposable
    {
        public string ProfileId;
        public string ProfileName;
        public bool IsGlobal;

        private List<SecretRecord> recordsList = new List<SecretRecord>();
        private List<SecretOptionValueEntry> optionEntriesList = new List<SecretOptionValueEntry>();

        private Dictionary<string, SecretRecord> recordsById = new Dictionary<string, SecretRecord>(StringComparer.Ordinal);
        private Dictionary<string, string> optionValuesById = new Dictionary<string, string>(StringComparer.Ordinal);

        public IReadOnlyDictionary<string, SecretRecord> Records => recordsById;
        public IReadOnlyDictionary<string, string> OptionValues => optionValuesById;

        public SecretRecord GetOrCreateRecord(string secretId)
        {
            if (string.IsNullOrEmpty(secretId))
                return null;
            if (!recordsById.TryGetValue(secretId, out var rec))
            {
                rec = new SecretRecord { SecretId = secretId };
                recordsById[secretId] = rec;
            }
            return rec;
        }

        public SecretRecord TryGetRecord(string secretId)
        {
            if (string.IsNullOrEmpty(secretId))
                return null;
            return recordsById.TryGetValue(secretId, out var rec) ? rec : null;
        }

        public SecretDisplayState GetDisplayState(string secretId)
        {
            var rec = TryGetRecord(secretId);
            return rec?.DisplayState ?? SecretDisplayState.Hidden;
        }

        public bool TryGetOptionRaw(string optionId, out string value)
        {
            if (string.IsNullOrEmpty(optionId))
            {
                value = null;
                return false;
            }
            return optionValuesById.TryGetValue(optionId, out value);
        }

        public void SetOptionRaw(string optionId, string serializedValue)
        {
            if (string.IsNullOrEmpty(optionId))
                return;
            if (serializedValue == null)
                optionValuesById.Remove(optionId);
            else
                optionValuesById[optionId] = serializedValue;
        }

        public int CountUnread()
        {
            int count = 0;
            foreach (var rec in recordsById.Values)
            {
                if (rec.Unread)
                    count++;
            }
            return count;
        }

        internal void RemoveRecordForQA(string secretId)
        {
            if (!string.IsNullOrEmpty(secretId))
                recordsById.Remove(secretId);
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref ProfileId, "profileId");
            Scribe_Values.Look(ref ProfileName, "profileName");
            Scribe_Values.Look(ref IsGlobal, "isGlobal", false);

            if (Scribe.mode == LoadSaveMode.Saving)
            {
                recordsList = new List<SecretRecord>(recordsById.Values);
                optionEntriesList = new List<SecretOptionValueEntry>(optionValuesById.Count);
                foreach (var kvp in optionValuesById)
                {
                    optionEntriesList.Add(new SecretOptionValueEntry
                    {
                        OptionId = kvp.Key,
                        SerializedValue = kvp.Value
                    });
                }
            }

            Scribe_Collections.Look(ref recordsList, "records", LookMode.Deep);
            Scribe_Collections.Look(ref optionEntriesList, "optionValues", LookMode.Deep);

            if (Scribe.mode == LoadSaveMode.LoadingVars || Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                recordsById.Clear();
                if (recordsList != null)
                {
                    foreach (var rec in recordsList)
                    {
                        if (rec != null && !string.IsNullOrEmpty(rec.SecretId))
                            recordsById[rec.SecretId] = rec;
                    }
                }

                optionValuesById.Clear();
                if (optionEntriesList != null)
                {
                    foreach (var entry in optionEntriesList)
                    {
                        if (entry != null && !string.IsNullOrEmpty(entry.OptionId))
                            optionValuesById[entry.OptionId] = entry.SerializedValue;
                    }
                }
            }
        }
    }

    public sealed class SecretOptionDefinition
    {
        public string OptionId;
        public string ModPackageId;
        public string LabelKey;
        public string TooltipKey;
        public string FallbackLabel;
        public string FallbackTooltip;
        public Type ValueType;
        public object DefaultValue;
        public List<string> RequiredSecretIds = new List<string>();
        public bool HasRange;
        public float MinValue;
        public float MaxValue;
        public float Step;
        public FloatDisplayMode DisplayMode = FloatDisplayMode.Raw;

        public string GetLabel()
        {
            if (!string.IsNullOrEmpty(LabelKey) && LabelKey.CanTranslate())
                return LabelKey.Translate().Resolve();
            return !string.IsNullOrEmpty(FallbackLabel) ? FallbackLabel : OptionId;
        }

        public string GetTooltip()
        {
            if (!string.IsNullOrEmpty(TooltipKey) && TooltipKey.CanTranslate())
                return TooltipKey.Translate().Resolve();
            return !string.IsNullOrEmpty(FallbackTooltip) ? FallbackTooltip : string.Empty;
        }
    }

    public sealed class OpportunityContext
    {
        public Map Map;
        public IntVec3 FocusCell = IntVec3.Invalid;
        public List<Thing> Subjects = new List<Thing>();
        public float FramingRadiusCells = 4.5f;
        public Func<bool> CustomPredicate;
        public bool HideLocationInLetter;
        public string OwnerModPackageId;

        public IntVec3 ResolveFocusCell()
        {
            if (FocusCell.IsValid)
                return FocusCell;
            if (Subjects != null)
            {
                for (int i = 0; i < Subjects.Count; i++)
                {
                    var t = Subjects[i];
                    if (t != null && t.Spawned && t.Position.IsValid)
                        return t.Position;
                }
            }
            return IntVec3.Invalid;
        }

        public Map ResolveMap()
        {
            if (Map != null)
                return Map;
            if (Subjects != null)
            {
                for (int i = 0; i < Subjects.Count; i++)
                {
                    var t = Subjects[i];
                    if (t != null && t.MapHeld != null)
                        return t.MapHeld;
                }
            }
            return null;
        }
    }

    public sealed class ActiveOpportunity
    {
        public long Handle;
        public string SecretId;
        public OpportunityContext Context;
        public IntVec3 FixedEventCell;
        public Map FixedEventMap;
        public float AttentiveAccumulatedSeconds;
        public float EligibleObservableSeconds;
        public bool WasEverObserved;
        public bool WasEverEligibleForMissedLetter;
        public bool WasValidatedThisOpportunity;
        public bool IsInitialDiscoveryOpportunity;
        public bool IsCancelled;
        public bool IsClosed;
        public int CustomPredicateErrorCount;
        public bool CustomPredicateDisabled;
        /// <summary>
        /// Anti-spoiler test session context token (null in Normal mode, "sessionId:seq" in SecretTestingActive).
        /// Prevents opportunities created during a test session from ever contaminating real profiles after closure.
        /// </summary>
        public string TestSessionContextToken;
    }
}
