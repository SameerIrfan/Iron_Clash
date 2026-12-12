using IronClash.Client.Flow;
using IronClash.Core.Data;
using IronClash.Core.Progression;
using UnityEngine;

namespace IronClash.Client.UI.Screens
{
    /// <summary>A robot joins the collection: shown on the turntable with its character, to use now or keep for later.</summary>
    public sealed class NewRobotScreen : UiScreen
    {
        public readonly RobotInstance Robot;
        public NewRobotScreen(RobotInstance robot) { Robot = robot; }

        public override string Background => "Bg_garage";
        public override Vector2? Showcase => new Vector2(0.69f, 0.42f);

        public override void Build()
        {
            var def = Robot.Def;
            GameAudio.Play("ui_confirm", ui: true);
            var p = UiKit.Panel("Panel", Root, TopLeft, new Vector2(30f, -125f), new Vector2(820f, 760f)).rectTransform;
            var title = UiKit.Label("Title", p, "newrobot.title", 34, TextAnchor.MiddleLeft, TopLeft, new Vector2(50f, -40f), new Vector2(720f, 50f));
            title.color = UiKit.Hazard;
            UiKit.Img("Rarity", p, Art.Rarity(def.Tier), TopLeft, new Vector2(46f, -110f), new Vector2(96f, 96f));
            var name = UiKit.Label("Name", p, null, 60, TextAnchor.MiddleLeft, TopLeft, new Vector2(160f, -104f), new Vector2(620f, 74f));
            name.text = def.Name;
            name.fontStyle = FontStyle.Bold;
            Hub.Small(p, L.T("archetype." + def.Archetype.ToString().ToLowerInvariant()) + " · " + Art.TierName(def.Tier), 26, TopLeft, new Vector2(160f, -174f), new Vector2(620f, 40f), UiKit.Muted, TextAnchor.MiddleLeft);

            var stats = Upgrades.EffectiveStats(def, Robot.Level);
            var lines = new[]
            {
                (L.T("stat.health"), stats.Health.ToString("N0")),
                (L.T("stat.armour"), stats.Armour.ToString("0")),
                (L.T("stat.speed"), stats.Speed.ToString("0.0") + " m/s"),
                (L.T("stat.strength"), stats.Strength.ToString("0")),
            };
            for (int i = 0; i < lines.Length; i++)
            {
                Hub.Small(p, lines[i].Item1, 28, TopLeft, new Vector2(50f, -270f - i * 58f), new Vector2(300f, 46f), UiKit.Muted, TextAnchor.MiddleLeft);
                Hub.Small(p, lines[i].Item2, 30, TopLeft, new Vector2(360f, -270f - i * 58f), new Vector2(240f, 46f), UiKit.TextColour, TextAnchor.MiddleRight).fontStyle = FontStyle.Bold;
            }
            var baseWeapon = Hub.Small(p, L.T("garage.base_weapon", WeaponTraits.WithTrait(GameData.BaseWeapon(def))), 28, TopLeft, new Vector2(50f, -512f), new Vector2(720f, 46f), UiKit.Hazard, TextAnchor.MiddleLeft);
            var trait = Art.TraitIcon(GameData.BaseWeapon(def));
            if (trait != null) Art.IconBefore(baseWeapon, trait, 44f);

            UiKit.MakeButton("UseRobot", p, "newrobot.use", Use, new Vector2(0f, 0f), new Vector2(50f, 50f), new Vector2(400f, 110f), "Icon_robots", primary: true);
            UiKit.MakeButton("LaterRobot", p, "newrobot.later", () => Router.Back(), new Vector2(1f, 0f), new Vector2(-50f, 50f), new Vector2(290f, 110f));
        }

        void Use()
        {
            LocalPlayer.Select(Robot);
            Router.Reset(new HomeScreen());
            Router.Push(new GarageScreen());
        }
    }
}
