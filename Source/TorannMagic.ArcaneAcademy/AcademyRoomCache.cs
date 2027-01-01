using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace TorannMagic.ArcaneAcademy
{
    public enum AcademyRoomRole
    {
        None = 0,
        StudyHall = 1,
        Scriptorium = 2,
        SpecimenGallery = 3,
        ElementalLab = 4
    }

    public sealed class CachedRoomInfo
    {
        public AcademyRoomRole Role;
        public int ArchiveCount;
        public int LecternCount;
        public int ThesisDeskCount;
        public int RelicCount;
        public bool HasBestiary;
        public bool HasMetamagic;
        public bool HasElementalOrEcology;
        public bool HasHiddenConduit;
        public int ValidatedTick;
    }

    /// <summary>
    /// Cached campus room-role tracker (#7 Campus Room Roles & Hidden Shortcuts).
    /// Zero per-tick scanning: entries refresh only when buildings spawn/despawn or after a long TTL.
    /// </summary>
    public sealed class MapComponent_ArcaneAcademy : MapComponent
    {
        private const int CacheTtlTicks = 2500;
        private readonly Dictionary<int, CachedRoomInfo> roomCache = new Dictionary<int, CachedRoomInfo>();
        private int activeTrialBuildingId;
        private int lastCampusSynergyCount;
        private int lastCampusCheckTick = -CacheTtlTicks;

        public bool HasCampusHiddenShortcut => lastCampusSynergyCount >= 2;
        public int ActiveCampusWingCount => lastCampusSynergyCount;

        public MapComponent_ArcaneAcademy(Map map) : base(map)
        {
        }

        public static MapComponent_ArcaneAcademy For(Map map) =>
            map?.GetComponent<MapComponent_ArcaneAcademy>();

        public void InvalidateRoom(Room room)
        {
            if (room != null) roomCache.Remove(room.ID);
            lastCampusCheckTick = -CacheTtlTicks;
        }

        public void InvalidateAllRooms()
        {
            roomCache.Clear();
            lastCampusCheckTick = -CacheTtlTicks;
        }

        public bool TryClaimTrialSlot(int buildingId)
        {
            if (activeTrialBuildingId != 0 && activeTrialBuildingId != buildingId)
                return false;
            activeTrialBuildingId = buildingId;
            return true;
        }

        public void ReleaseTrialSlot(int buildingId)
        {
            if (activeTrialBuildingId == buildingId)
                activeTrialBuildingId = 0;
        }

        public CachedRoomInfo GetRoomInfo(Thing building)
        {
            if (building == null || !building.Spawned || map == null)
                return new CachedRoomInfo();

            Room room = building.GetRoom();
            if (room == null || room.PsychologicallyOutdoors)
                return new CachedRoomInfo();

            int now = Find.TickManager?.TicksGame ?? 0;
            if (roomCache.TryGetValue(room.ID, out var cached) && (now - cached.ValidatedTick) < CacheTtlTicks)
                return cached;

            AcademyDefs.EnsureInitialized();
            var info = new CachedRoomInfo { ValidatedTick = now };
            var things = room.ContainedAndAdjacentThings;
            bool hasResearchBench = false;

            for (int i = 0; i < things.Count; i++)
            {
                Thing t = things[i];
                if (t == null || !t.Spawned) continue;
                ThingDef d = t.def;

                if (d == AcademyDefs.ArchiveBookcase) info.ArchiveCount++;
                else if (d == AcademyDefs.MentorLectern) info.LecternCount++;
                else if (d == AcademyDefs.ThesisDesk) info.ThesisDeskCount++;
                else if (d == AcademyDefs.BestiaryStand) info.HasBestiary = true;
                else if (d == AcademyDefs.MetamagicUnknownAspect || d == AcademyDefs.MetamagicAltarOfAspects) info.HasMetamagic = true;
                else if (d == AcademyDefs.AetherResonancePlanter || d == AcademyDefs.AetherLightningRod) info.HasElementalOrEcology = true;
                else if (d == ThingDefOf.SimpleResearchBench || d == AcademyDefs.HiTechResearchBench) hasResearchBench = true;
                else
                {
                    for (int r = 0; r < AcademyDefs.RelicDefs.Length; r++)
                    {
                        if (d == AcademyDefs.RelicDefs[r])
                        {
                            info.RelicCount++;
                            break;
                        }
                    }
                }
            }

            if (info.HasBestiary && info.RelicCount > 0)
                info.Role = AcademyRoomRole.SpecimenGallery;
            else if (info.HasElementalOrEcology && info.HasMetamagic)
                info.Role = AcademyRoomRole.ElementalLab;
            else if (info.ThesisDeskCount > 0 && (info.ArchiveCount > 0 || hasResearchBench))
                info.Role = AcademyRoomRole.Scriptorium;
            else if (info.LecternCount > 0 && info.ArchiveCount >= 1)
                info.Role = AcademyRoomRole.StudyHall;
            else
                info.Role = AcademyRoomRole.None;

            RefreshCampusShortcutCount(now);
            info.HasHiddenConduit = lastCampusSynergyCount >= 2;

            roomCache[room.ID] = info;
            return info;
        }

        private void RefreshCampusShortcutCount(int now)
        {
            if (now - lastCampusCheckTick < CacheTtlTicks && lastCampusSynergyCount > 0) return;
            lastCampusCheckTick = now;

            bool hasStudy = false;
            bool hasScriptorium = false;
            bool hasGallery = false;
            bool hasLab = false;

            foreach (var kv in roomCache)
            {
                switch (kv.Value.Role)
                {
                    case AcademyRoomRole.StudyHall: hasStudy = true; break;
                    case AcademyRoomRole.Scriptorium: hasScriptorium = true; break;
                    case AcademyRoomRole.SpecimenGallery: hasGallery = true; break;
                    case AcademyRoomRole.ElementalLab: hasLab = true; break;
                }
            }

            int count = 0;
            if (hasStudy) count++;
            if (hasScriptorium) count++;
            if (hasGallery) count++;
            if (hasLab) count++;
            lastCampusSynergyCount = count;
        }

        public static string RoleLabelKey(AcademyRoomRole role) => role switch
        {
            AcademyRoomRole.StudyHall => "TM_AAc_Role_StudyHall",
            AcademyRoomRole.Scriptorium => "TM_AAc_Role_Scriptorium",
            AcademyRoomRole.SpecimenGallery => "TM_AAc_Role_Gallery",
            AcademyRoomRole.ElementalLab => "TM_AAc_Role_ElementalLab",
            _ => "TM_AAc_Role_None"
        };
    }
}
