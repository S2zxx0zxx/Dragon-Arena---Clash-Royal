using System;
using System.Collections.Generic;

namespace DragonArena.V5
{
    // Opaque owner-supplied resource identities (e.g. verified GUID + local
    // file ID). Never infer these from array index, filename, or reference APK.
    public sealed class FoodThemeResource
    {
        private readonly HashSet<string> graphics;
        public string Id {get;}
        public string Preview {get;}
        public int GraphicCount=>graphics.Count;
        public FoodThemeResource(string id,string preview,IEnumerable<string> graphicIds)
        {
            if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(preview)||graphicIds==null)
                throw new ArgumentException("Invalid theme projection.");
            graphics=new HashSet<string>(StringComparer.Ordinal);
            foreach(var g in graphicIds)
                if(string.IsNullOrWhiteSpace(g)||!graphics.Add(g)||graphics.Count>67)
                    throw new ArgumentException("Invalid or duplicate food graphic.");
            if(graphics.Count==0)throw new ArgumentException("Empty food theme.");
            Id=id;Preview=preview;
        }
        public bool ContainsGraphic(string graphic)=>graphic!=null&&graphics.Contains(graphic);
        internal IEnumerable<string> Graphics(){foreach(var g in graphics)yield return g;}
    }

    public sealed class PitResource
    {
        public string Id {get;}
        public string Preview {get;}
        public string Material {get;}
        public string Texture {get;}
        public PitResource(string id,string preview,string material,string texture)
        {
            if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(preview)||
                string.IsNullOrWhiteSpace(material)||string.IsNullOrWhiteSpace(texture))
                throw new ArgumentException("Invalid pit projection.");
            Id=id;Preview=preview;Material=material;Texture=texture;
        }
    }

    // Validates the locked P04 distribution without assuming which real
    // serialized ID corresponds to each theme. No new catalog or save keys.
    public sealed class ResourceCatalog
    {
        public const int GraphicCount=67;
        private readonly Dictionary<string,FoodThemeResource> food=
            new Dictionary<string,FoodThemeResource>(StringComparer.Ordinal);
        private readonly Dictionary<string,PitResource> pits=
            new Dictionary<string,PitResource>(StringComparer.Ordinal);
        public ResourceCatalog(IEnumerable<FoodThemeResource> themes,IEnumerable<PitResource> arenas)
        {
            if(themes==null||arenas==null)throw new ArgumentNullException();
            var allGraphics=new HashSet<string>(StringComparer.Ordinal);
            var counts=new List<int>();
            foreach(var theme in themes)
            {
                if(theme==null||food.ContainsKey(theme.Id)||food.Count>=SettingsCatalog.FoodCount)
                    throw new ArgumentException("Invalid or duplicate theme.");
                food.Add(theme.Id,theme);counts.Add(theme.GraphicCount);
                foreach(var g in theme.Graphics())
                    if(!allGraphics.Add(g))throw new ArgumentException("Shared duplicate food graphic.");
            }
            counts.Sort();
            int[] expected={3,12,12,12,13,15};
            if(counts.Count!=expected.Length||allGraphics.Count!=GraphicCount)
                throw new ArgumentException("Unexpected food catalog size.");
            for(int i=0;i<expected.Length;i++)
                if(counts[i]!=expected[i])throw new ArgumentException("Unexpected food theme distribution.");
            foreach(var pit in arenas)
            {
                if(pit==null||pits.ContainsKey(pit.Id)||pits.Count>=SettingsCatalog.PitCount)
                    throw new ArgumentException("Invalid or duplicate pit.");
                foreach(var old in pits.Values)
                    if(old.Material==pit.Material&&old.Texture==pit.Texture)
                        throw new ArgumentException("Duplicate pit material/texture pair.");
                pits.Add(pit.Id,pit);
            }
            if(pits.Count!=SettingsCatalog.PitCount)throw new ArgumentException("Unexpected pit catalog size.");
        }
        public SettingsCatalog CreateSettingsCatalog()=>new SettingsCatalog(food.Keys,pits.Keys);
        public bool TryGetFood(string id,out FoodThemeResource theme)
        {
            theme=null;return id!=null&&food.TryGetValue(id,out theme);
        }
        public bool TryGetPit(string id,out PitResource pit)
        {
            pit=null;return id!=null&&pits.TryGetValue(id,out pit);
        }
    }

    // Same authoritative snapshot used by V5-06. This is an observation, not
    // a mutation API or a second selected-theme/pit authority.
    public sealed class ResourceSelection
    {
        public SettingsSnapshot Settings {get;}
        public FoodThemeResource Food {get;}
        public PitResource Pit {get;}
        internal ResourceSelection(SettingsSnapshot settings,FoodThemeResource food,PitResource pit)
        {Settings=settings;Food=food;Pit=pit;}

        public bool MatchesPreviews(string foodPreview,string pitPreview)=>
            Food.Preview==foodPreview&&Pit.Preview==pitPreview;
        public bool MatchesFoodGraphic(string themeId,string graphicId)=>
            Food.Id==themeId&&Food.ContainsGraphic(graphicId);
        public bool MatchesPit(string pitId,string material,string texture)=>
            Pit.Id==pitId&&Pit.Material==material&&Pit.Texture==texture;
    }

    // Bounded projection of actual committed settings. Context and revision
    // are owner-managed, not durable identifiers. No optimistic changes.
    // A match may use a previously captured selection only under its actual
    // owner's verified appearance policy. No mid-match selection policy here.
    public sealed class ResourceSelectionView
    {
        private readonly ResourceCatalog catalog;
        public long Context {get;private set;}
        public ResourceSelection Current {get;private set;}
        public ResourceSelectionView(ResourceCatalog catalog)
        {this.catalog=catalog??throw new ArgumentNullException(nameof(catalog));}
        public bool SwitchContext(long next)
        {
            if(next<=Context)return false;
            Context=next;Current=null;return true;
        }
        public bool RefreshCommitted(SettingsSnapshot snapshot)
        {
            if(snapshot==null||Context<=0||snapshot.Context!=Context||
                (Current!=null&&snapshot.Revision<=Current.Settings.Revision)||
                !catalog.TryGetFood(snapshot.FoodId,out var food)||
                !catalog.TryGetPit(snapshot.PitId,out var pit))return false;
            Current=new ResourceSelection(snapshot,food,pit);return true;
        }
        public bool MatchesCurrentPreviews(long context,long revision,string foodPreview,string pitPreview)=>
            Current!=null&&context==Context&&revision==Current.Settings.Revision&&
            Current.MatchesPreviews(foodPreview,pitPreview);
    }

    // Optional diagnostic for actual pooled food checkout. Each owner-supplied
    // generation describes a completed configuration, not a new pool lease
    // or permission to claim food. Reject stale callbacks, wrong theme/graphic,
    // duplicate generation, and wrong match without touching the GameObject.
    // One instance per actual pooled object; owners must call Retire on return.
    public sealed class FoodAppearanceCheck
    {
        private long generation,match;
        private ResourceSelection selection;
        public bool IsActive=>selection!=null;
        public bool ObserveCheckout(long ownerMatch,long nextGeneration,ResourceSelection expected,
            string actualTheme,string actualGraphic)
        {
            if(IsActive||ownerMatch<=0||ownerMatch<match||nextGeneration<=generation||
                expected==null||!expected.MatchesFoodGraphic(actualTheme,actualGraphic))return false;
            match=ownerMatch;generation=nextGeneration;selection=expected;return true;
        }
        public bool Matches(long ownerMatch,long ownerGeneration,string actualTheme,string actualGraphic)=>
            IsActive&&ownerMatch==match&&ownerGeneration==generation&&
            selection.MatchesFoodGraphic(actualTheme,actualGraphic);
        public bool Retire(long ownerMatch,long ownerGeneration)
        {
            if(!IsActive||ownerMatch!=match||ownerGeneration!=generation)return false;
            selection=null;return true;
        }
    }
}
