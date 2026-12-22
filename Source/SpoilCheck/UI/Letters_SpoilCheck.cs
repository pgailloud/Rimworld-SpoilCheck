using System.Collections.Generic;
using RimWorld;
using SpoilCheck.Observation;
using SpoilCheck.Photo;
using SpoilCheck.Profiles;
using Verse;

namespace SpoilCheck.UI
{
    public sealed class ChoiceLetter_SpoilCheckDiscovery : ChoiceLetter
    {
        public string SecretId;
        public long InitialOpportunityHandle;
        public bool IsSpoiledEncounter;
        /// <summary>
        /// True when created inside an isolated SecretTesting session.
        /// Persisted only so that if a save was accidentally written mid-test, loading in Normal mode purges it cleanly.
        /// </summary>
        public bool IsFromTestSession;

        public override bool CanShowInLetterStack => true;

        public override IEnumerable<DiaOption> Choices
        {
            get
            {
                if (!string.IsNullOrEmpty(SecretId))
                {
                    var openOpt = new DiaOption("SpoilCheck_Letter_OpenCard".Translate())
                    {
                        action = () =>
                        {
                            MainTabWindow_SpoilCheck.OpenToSecret(SecretId);
                            Find.LetterStack.RemoveLetter(this);
                        },
                        resolveTree = true
                    };
                    yield return openOpt;
                }

                // Retake manual photo ONLY while the initial natural discovery opportunity is STILL open
                if (!IsSpoiledEncounter && InitialOpportunityHandle > 0 && ObservationManager.IsOpportunityOpen(InitialOpportunityHandle))
                {
                    var retakeOpt = new DiaOption("SpoilCheck_Letter_RetakePhoto".Translate())
                    {
                        action = () =>
                        {
                            WaylithPhotoCapture.OpenManualViewfinder(SecretId, InitialOpportunityHandle);
                        },
                        resolveTree = true
                    };
                    yield return retakeOpt;
                }

                if (lookTargets != null && lookTargets.IsValid())
                {
                    yield return Option_JumpToLocationAndPostpone;
                }

                yield return Option_Close;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref SecretId, "secretId");
            Scribe_Values.Look(ref IsSpoiledEncounter, "isSpoiledEncounter", false);
            Scribe_Values.Look(ref IsFromTestSession, "isFromTestSession", false);
            // InitialOpportunityHandle is intentionally runtime-only (not persisted across reload)
        }
    }

    public sealed class ChoiceLetter_SpoilCheckMissed : ChoiceLetter
    {
        public bool IsFromTestSession;

        public override bool CanShowInLetterStack => true;

        public override IEnumerable<DiaOption> Choices
        {
            get
            {
                if (lookTargets != null && lookTargets.IsValid())
                {
                    yield return Option_JumpToLocationAndPostpone;
                }
                yield return Option_Close;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref IsFromTestSession, "isFromTestSession", false);
        }
    }
}
