// Written by ArtSource/tools/make_fittings.py from the owner's weapon and shield pack. Do not edit by hand.
using System.Collections.Generic;

namespace IronClash.Core.Data
{
    public static partial class Fittings
    {
        // Model: the add-on it is, and how far its working end reaches from the robot's centre (metres, forward positive; behind
        // when negative). Anvil's models each bring a longer hammer for its own arm. Pair: the second part's place beside the first.
        static readonly Dictionary<string, Robot> Table = new Dictionary<string, Robot>
        {
            ["jugg_anvil"] = new Robot
            {
                Models =
                {
                    ["AN-01"] = new Model("flamer", 1.19f, hammer: 1.68f),
                    ["AN-02"] = new Model("flamer", -1.06f, hammer: 1.68f),
                    ["AN-03"] = new Model("blade", 1.84f, hammer: 2.24f),
                    ["AN-05"] = new Model("shocker", 1.39f, hammer: 1.88f),
                    ["AN-06"] = new Model("shield_front", 0f, hammer: 1.68f),
                    ["AN-07"] = new Model("shield_wrap", 0f, hammer: 1.68f),
                },
                Alone = { "AN-01", "AN-03", "AN-05", "AN-06", "AN-07" },
                Pairs =
                {
                    new Pair("AN-01", "AN-07", hammer: "AN-01"),
                    new Pair("AN-02", "AN-03", hammer: "AN-03"),
                    new Pair("AN-02", "AN-05", hammer: "AN-05"),
                    new Pair("AN-02", "AN-06", hammer: "AN-02"),
                    new Pair("AN-03", "AN-05", turned: true, hammer: "AN-03"),
                    new Pair("AN-06", "AN-03", turned: true, hammer: "AN-03"),
                    new Pair("AN-03", "AN-07", hammer: "AN-03"),
                    new Pair("AN-06", "AN-05", turned: true, hammer: "AN-05"),
                    new Pair("AN-05", "AN-07", hammer: "AN-05"),
                    new Pair("AN-06", "AN-07", hammer: "AN-06"),
                },
            },
            ["brawler_bolt"] = new Robot
            {
                Models =
                {
                    ["BO-01"] = new Model("blade", -1.53f),
                    ["BO-02"] = new Model("chainsaw", 1.52f),
                    ["BO-03"] = new Model("flamer", 0.83f),
                    ["BO-04"] = new Model("hammer", 1.60f),
                    ["BO-05"] = new Model("shield_front", 0f),
                    ["BO-06"] = new Model("shield_wrap", 0f),
                },
                Alone = { "BO-01", "BO-02", "BO-03", "BO-04", "BO-05", "BO-06" },
                Pairs =
                {
                    new Pair("BO-01", "BO-02"),
                    new Pair("BO-01", "BO-03"),
                    new Pair("BO-01", "BO-04", z: 0.055f, tall: 1.056f),
                    new Pair("BO-01", "BO-05"),
                    new Pair("BO-01", "BO-06"),
                    new Pair("BO-02", "BO-03", turned: true),
                    new Pair("BO-04", "BO-02", x: -0.365f),
                    new Pair("BO-02", "BO-05"),
                    new Pair("BO-02", "BO-06"),
                    new Pair("BO-03", "BO-04", z: 0.112f, tall: 1.251f),
                    new Pair("BO-03", "BO-05"),
                    new Pair("BO-03", "BO-06"),
                    new Pair("BO-04", "BO-05"),
                    new Pair("BO-04", "BO-06"),
                    new Pair("BO-05", "BO-06"),
                },
            },
            ["jugg_bulwark"] = new Robot
            {
                Models =
                {
                    ["BU-01"] = new Model("blade", 2.11f),
                    ["BU-02"] = new Model("chainsaw", 1.96f),
                    ["BU-03"] = new Model("shocker", 1.25f),
                    ["BU-04"] = new Model("flamer", 1.06f),
                    ["BU-05"] = new Model("hammer", 1.77f),
                    ["BU-06"] = new Model("shield_front", 0f),
                    ["BU-07"] = new Model("shield_wrap", 0f),
                },
                Alone = { "BU-01", "BU-02", "BU-03", "BU-04", "BU-05", "BU-06", "BU-07" },
                Pairs =
                {
                    new Pair("BU-01", "BU-02"),
                    new Pair("BU-01", "BU-03", turned: true),
                    new Pair("BU-01", "BU-04"),
                    new Pair("BU-01", "BU-05", turned: true, x: -0.248f),
                    new Pair("BU-06", "BU-01", turned: true, z: 0.085f),
                    new Pair("BU-01", "BU-07"),
                    new Pair("BU-02", "BU-03"),
                    new Pair("BU-02", "BU-04", turned: true),
                    new Pair("BU-02", "BU-05", x: -0.365f),
                    new Pair("BU-02", "BU-06"),
                    new Pair("BU-02", "BU-07"),
                    new Pair("BU-03", "BU-04"),
                    new Pair("BU-03", "BU-05"),
                    new Pair("BU-06", "BU-03", turned: true),
                    new Pair("BU-03", "BU-07"),
                    new Pair("BU-04", "BU-05"),
                    new Pair("BU-06", "BU-04", turned: true),
                    new Pair("BU-04", "BU-07"),
                    new Pair("BU-05", "BU-06"),
                    new Pair("BU-05", "BU-07"),
                    new Pair("BU-06", "BU-07"),
                },
            },
            ["striker_dart"] = new Robot
            {
                Models =
                {
                    ["DA-01"] = new Model("blade", 1.09f),
                    ["DA-02"] = new Model("chainsaw", 1.77f),
                    ["DA-03"] = new Model("shocker", 0.93f),
                    ["DA-04"] = new Model("flamer", 0.54f),
                    ["DA-05"] = new Model("shield_front", 0f),
                    ["DA-06"] = new Model("shield_wrap", 0f),
                },
                Alone = { "DA-01", "DA-02", "DA-03", "DA-04", "DA-05", "DA-06" },
                Pairs =
                {
                    new Pair("DA-01", "DA-02", turned: true),
                    new Pair("DA-01", "DA-03"),
                    new Pair("DA-01", "DA-04"),
                    new Pair("DA-01", "DA-05", z: 0.055f),
                    new Pair("DA-01", "DA-06"),
                    new Pair("DA-02", "DA-03"),
                    new Pair("DA-02", "DA-04", turned: true),
                    new Pair("DA-02", "DA-05"),
                    new Pair("DA-02", "DA-06"),
                    new Pair("DA-03", "DA-04", turned: true),
                    new Pair("DA-03", "DA-05", y: 0.112f, z: 0.055f),
                    new Pair("DA-03", "DA-06"),
                    new Pair("DA-04", "DA-05"),
                    new Pair("DA-04", "DA-06"),
                    new Pair("DA-06", "DA-05", z: 0.055f),
                },
            },
            ["vanguard_ironcrusher"] = new Robot
            {
                Models =
                {
                    ["IC-01"] = new Model("blade", 1.32f),
                    ["IC-02"] = new Model("chainsaw", 1.39f),
                    ["IC-03"] = new Model("shocker", 1.21f),
                    ["IC-04"] = new Model("flamer", 0.68f),
                    ["IC-05"] = new Model("hammer", 1.74f),
                    ["IC-06"] = new Model("shield_front", 0f),
                    ["IC-07"] = new Model("shield_wrap", 0f),
                },
                Alone = { "IC-01", "IC-02", "IC-03", "IC-04", "IC-05", "IC-06", "IC-07" },
                Pairs =
                {
                    new Pair("IC-01", "IC-02"),
                    new Pair("IC-01", "IC-03", turned: true),
                    new Pair("IC-01", "IC-04", turned: true),
                    new Pair("IC-01", "IC-05", x: -0.310f),
                    new Pair("IC-06", "IC-01", turned: true, z: -0.175f),
                    new Pair("IC-01", "IC-07"),
                    new Pair("IC-02", "IC-03", turned: true),
                    new Pair("IC-02", "IC-04", turned: true),
                    new Pair("IC-02", "IC-05"),
                    new Pair("IC-06", "IC-02", turned: true),
                    new Pair("IC-02", "IC-07"),
                    new Pair("IC-03", "IC-04", turned: true),
                    new Pair("IC-03", "IC-05"),
                    new Pair("IC-06", "IC-03", turned: true),
                    new Pair("IC-03", "IC-07"),
                    new Pair("IC-05", "IC-04", x: -0.479f, y: 0.033f, z: -0.260f, wide: 0.500f),
                    new Pair("IC-06", "IC-04", turned: true),
                    new Pair("IC-04", "IC-07"),
                    new Pair("IC-05", "IC-06"),
                    new Pair("IC-05", "IC-07"),
                    new Pair("IC-06", "IC-07"),
                },
            },
            ["brawler_riveter"] = new Robot
            {
                Models =
                {
                    ["RI-01"] = new Model("blade", 1.52f),
                    ["RI-02"] = new Model("chainsaw", 1.80f),
                    ["RI-03"] = new Model("shocker", 1.33f),
                    ["RI-04"] = new Model("flamer", 0.96f),
                    ["RI-05"] = new Model("hammer", 1.72f),
                    ["RI-06"] = new Model("shield_front", 0f),
                    ["RI-07"] = new Model("shield_wrap", 0f),
                },
                Alone = { "RI-01", "RI-02", "RI-03", "RI-04", "RI-05", "RI-06", "RI-07" },
                Pairs =
                {
                    new Pair("RI-01", "RI-02"),
                    new Pair("RI-01", "RI-03", turned: true),
                    new Pair("RI-01", "RI-04"),
                    new Pair("RI-01", "RI-05"),
                    new Pair("RI-06", "RI-01", y: 0.056f, z: 0.112f),
                    new Pair("RI-01", "RI-07"),
                    new Pair("RI-02", "RI-03"),
                    new Pair("RI-02", "RI-04", turned: true),
                    new Pair("RI-02", "RI-05", x: -0.310f),
                    new Pair("RI-02", "RI-06"),
                    new Pair("RI-02", "RI-07"),
                    new Pair("RI-03", "RI-04"),
                    new Pair("RI-03", "RI-05"),
                    new Pair("RI-06", "RI-03", turned: true),
                    new Pair("RI-03", "RI-07"),
                    new Pair("RI-04", "RI-05", z: 0.055f, tall: 1.056f),
                    new Pair("RI-04", "RI-06", z: 0.180f),
                    new Pair("RI-04", "RI-07"),
                    new Pair("RI-05", "RI-06"),
                    new Pair("RI-05", "RI-07"),
                    new Pair("RI-06", "RI-07"),
                },
            },
            ["ripper_roborage"] = new Robot
            {
                Models =
                {
                    ["RR-01"] = new Model("shocker", 1.39f),
                    ["RR-02"] = new Model("flamer", -1.06f),
                    ["RR-02B"] = new Model("flamer", 1.21f),
                    ["RR-03"] = new Model("shield_front", 0f),
                    ["RR-04"] = new Model("shield_wrap", 0f),
                },
                Alone = { "RR-01", "RR-02B", "RR-03", "RR-04" },
                Pairs =
                {
                    new Pair("RR-01", "RR-02"),
                    new Pair("RR-03", "RR-01", turned: true, z: 0.175f),
                    new Pair("RR-01", "RR-04"),
                    new Pair("RR-02", "RR-03"),
                    new Pair("RR-02B", "RR-04"),
                    new Pair("RR-03", "RR-04"),
                },
            },
            ["trickster_yarddog"] = new Robot
            {
                Models =
                {
                    ["YD-01"] = new Model("blade", 1.37f),
                    ["YD-02"] = new Model("chainsaw", 1.58f),
                    ["YD-03"] = new Model("shocker", 1.47f),
                    ["YD-04"] = new Model("flamer", 0.82f),
                    ["YD-04B"] = new Model("flamer", 0.85f),
                    ["YD-05"] = new Model("shield_front", 0f),
                    ["YD-06"] = new Model("shield_wrap", 0f),
                },
                Alone = { "YD-01", "YD-02", "YD-03", "YD-04", "YD-05", "YD-06" },
                Pairs =
                {
                    new Pair("YD-01", "YD-02", turned: true),
                    new Pair("YD-01", "YD-03"),
                    new Pair("YD-01", "YD-04", turned: true),
                    new Pair("YD-05", "YD-01", turned: true, z: -0.085f),
                    new Pair("YD-01", "YD-06"),
                    new Pair("YD-02", "YD-03"),
                    new Pair("YD-02", "YD-04B"),
                    new Pair("YD-02", "YD-05", y: 0.112f, z: -0.070f),
                    new Pair("YD-02", "YD-06"),
                    new Pair("YD-03", "YD-04"),
                    new Pair("YD-03", "YD-05"),
                    new Pair("YD-03", "YD-06"),
                    new Pair("YD-05", "YD-04", turned: true),
                    new Pair("YD-04", "YD-06"),
                    new Pair("YD-05", "YD-06"),
                },
            },
        };
    }
}
