using System;
using System.Collections.Generic;

namespace DragonArena.V5
{
    public enum HomeRegion
    {
        Profile = 0,
        Logo = 1,
        Coins = 2,
        BestScore = 3,
        Audio = 4,
        SpinWheel = 5,
        RemoveAds = 6,
        HowToPlay = 7,
        Settings = 8,
        FoodTile = 9,
        PitTile = 10,
        Shop = 11,
        Boosters = 12,
        Skins = 13,
        SnakePreview = 14,
        FreeCoins = 15,
        Play = 16
    }

    public enum HomeAction
    {
        Profile, EditNickname, Shop, Audio, SpinWheel, RemoveAds,
        HowToPlay, FoodSelection, PitSelection, Boosters, Skins,
        FreeCoins, Play, BestScore
    }

    public readonly struct HomeBounds
    {
        public readonly float XMin, YMin, XMax, YMax;
        public HomeBounds(float xMin, float yMin, float xMax, float yMax)
        {
            XMin = xMin; YMin = yMin; XMax = xMax; YMax = yMax;
        }
        public float Width => XMax - XMin;
        public float Height => YMax - YMin;
        public bool IsValid => !float.IsNaN(XMin) && !float.IsNaN(YMin) &&
            !float.IsNaN(XMax) && !float.IsNaN(YMax) &&
            XMin >= 0f && YMin >= 0f && XMax <= 1f && YMax <= 1f &&
            Width > 0f && Height > 0f;
    }

    // Reference normalized to the 1536x597 content area, excluding ad reservation.
    // Coordinates are manual screenshot-derived regions, not extracted scene transforms.
    public static class HomeLayout
    {
        public const int Count = 17;
        private static readonly HomeBounds[] Regions =
        {
            new HomeBounds(0.004557292f, 0.829145729f, 0.196614583f, 0.976549414f), // Profile
            new HomeBounds(0.418619792f, 0.656616415f, 0.593750000f, 0.966499162f), // Logo
            new HomeBounds(0.856119792f, 0.871021776f, 0.976562500f, 0.956448911f), // Coins
            new HomeBounds(0.856119792f, 0.721943049f, 0.976562500f, 0.832495812f), // Best score
            new HomeBounds(0.018880208f, 0.681742044f, 0.055989583f, 0.788944724f), // Audio
            new HomeBounds(0.011067708f, 0.467336683f, 0.062500000f, 0.633165829f), // Spin wheel
            new HomeBounds(0.012369792f, 0.289782245f, 0.063802083f, 0.433835846f), // Remove ads
            new HomeBounds(0.009765625f, 0.189279732f, 0.135416667f, 0.249581240f), // How to play
            new HomeBounds(0.009765625f, 0.010050251f, 0.135416667f, 0.180904523f), // Settings
            new HomeBounds(0.025390625f, 0.038525963f, 0.068359375f, 0.139028476f), // Food tile
            new HomeBounds(0.077473958f, 0.038525963f, 0.119791667f, 0.139028476f), // Pit tile
            new HomeBounds(0.149739583f, 0.008375209f, 0.197916667f, 0.180904523f), // Shop
            new HomeBounds(0.208984375f, 0.008375209f, 0.266927083f, 0.180904523f), // Boosters
            new HomeBounds(0.279296875f, 0.008375209f, 0.326171875f, 0.180904523f), // Skins
            new HomeBounds(0.214192708f, 0.321608040f, 0.594401042f, 0.589614740f), // Snake preview
            new HomeBounds(0.846354167f, 0.465661642f, 0.987630208f, 0.604690117f), // Free coins
            new HomeBounds(0.843098958f, 0.020100503f, 0.990885417f, 0.430485762f), // Play
        };

        public static HomeBounds Get(HomeRegion region)
        {
            int index = (int)region;
            if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(region));
            return Regions[index];
        }

        // Convert root-space rectangle into a parent's own normalized coordinates.
        // Use for food/pit children of the Settings region, not double root anchoring.
        public static bool TryRelative(HomeBounds child, HomeBounds parent, out HomeBounds relative)
        {
            relative = default;
            if (!child.IsValid || !parent.IsValid || child.XMin < parent.XMin ||
                child.YMin < parent.YMin || child.XMax > parent.XMax || child.YMax > parent.YMax)
                return false;
            relative = new HomeBounds((child.XMin-parent.XMin)/parent.Width,
                (child.YMin-parent.YMin)/parent.Height, (child.XMax-parent.XMin)/parent.Width,
                (child.YMax-parent.YMin)/parent.Height);
            return relative.IsValid;
        }
    }

    // No wallet, profile, save or reward ownership. Explicitly supplied view snapshot.
    public sealed class HomeSnapshot
    {
        public string Nickname { get; }
        public long Coins { get; }
        public long BestScore { get; }
        public int Level { get; }
        public float XpFraction { get; }
        public bool AudioEnabled { get; }
        public bool RemoveAdsOwned { get; }

        public HomeSnapshot(string nickname, long coins, long bestScore, int level,
            float xpFraction, bool audioEnabled, bool removeAdsOwned)
        {
            if (coins < 0 || bestScore < 0 || level < 0 ||
                float.IsNaN(xpFraction) || float.IsInfinity(xpFraction) ||
                xpFraction < 0f || xpFraction > 1f)
                throw new ArgumentOutOfRangeException("snapshot");
            Nickname = nickname ?? string.Empty;
            Coins = coins; BestScore = bestScore; Level = level;
            XpFraction = xpFraction; AudioEnabled = audioEnabled;
            RemoveAdsOwned = removeAdsOwned;
        }
    }

    // A synchronous reentry guard; accepted asynchronous requests remain pending
    // until the authoritative navigation/purchase owner explicitly completes them.
    public sealed class HomeActionGate
    {
        private readonly HashSet<HomeAction> available = new HashSet<HomeAction>();
        private long generation;
        private long pending;
        public long Pending => pending;
        public void SetAvailable(HomeAction action, bool enabled)
        {
            if (!Enum.IsDefined(typeof(HomeAction), action)) return;
            if (enabled) available.Add(action); else available.Remove(action);
        }
        public void ClearAvailability() => available.Clear();
        public bool CanRequest(HomeAction action) => pending == 0 && available.Contains(action);
        public long Begin(HomeAction action)
        {
            if (!CanRequest(action) || generation == long.MaxValue) return 0;
            pending = ++generation;
            return pending;
        }
        public bool Complete(long token)
        {
            if (token <= 0 || token != pending) return false;
            pending = 0;
            return true;
        }
    }
}
