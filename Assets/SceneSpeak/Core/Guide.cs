using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SceneSpeak.Core
{
    /// <summary>
    /// The list of keywords and objects shown in the app and in docs/GUIDE.md. The words come from the same tables the parser uses,
    /// and a test runs every example, so the guide can't promise something the app doesn't understand.
    /// </summary>
    public static class Guide
    {
        public sealed class Entry
        {
            public string Section, Title, What; public string[] Words, Examples;
        }

        /// <summary>The scene the examples are tried in.</summary>
        public static readonly string[] Practice =
        {
            "add a road", "add a house 6 meters behind the road", "add a red car on the road", "add a table 8 meters in front of the road", "add a lamp on the table", "add a chair next to the table",
            "add a sofa 3 meters to the left of the table", "add two trees 4 meters to the right of the table"
        };

        static readonly List<Entry> list = new List<Entry>();
        public static IReadOnlyList<Entry> Keywords { get { if (list.Count == 0) Fill(); return list; } }

        static string section;
        static string[] Say(Tok kind, string value, int most = 14) => Lexicon.WordsFor(kind, value).Take(most).ToArray();
        static void E(string title, string what, string[] words, params string[] examples) => list.Add(new Entry { Section = section, Title = title, What = what, Words = words, Examples = examples });
        static string[] W(string words) => words.Split(new[] { ", " }, StringSplitOptions.None);

        static void Fill()
        {
            section = "Put things in";
            E("Add", "Creates objects. Say how many, what size and what colour in any combination.", Say(Tok.Verb, "add"), "add a car", "add three big red trees", "i want a sofa and two lamps");
            E("How many", "An exact number or a rough one.", W("a, two, 12, a couple of, a few, several, a dozen, a pair of, a bunch of"), "add a dozen trees scattered", "add a few rocks");
            E("With", "Gives the new thing something of its own.", Say(Tok.With, ""), "add a desk with a laptop and a lamp on it", "add 3 tables each with two chairs");
            E("Surround", "Puts things all the way round something.", Say(Tok.Verb, "surround"), "surround the table with 6 chairs");
            E("Fence", "Builds a fence or wall around something, with a gate if you like.", W("fence in, put a fence around, wall in, with a gate"), "put a fence around the house", "fence the house in and add a gate in the front");
            E("A fence for each", "Every one gets its own. The fence follows when the house moves or grows.", W("a fence around each, each with its own fence"), "add 3 houses in a row and add a fence around each house");
            E("Stack", "Builds a tower.", Say(Tok.Verb, "stack"), "stack 4 cubes");
            E("Scatter", "Drops things in random places.", Say(Tok.Verb, "scatter").Concat(new[] { "scattered", "everywhere", "randomly" }).ToArray(), "scatter 8 rocks", "add ten trees everywhere");
            E("Fill and decorate", "Covers a surface, or furnishes it for you.", Say(Tok.Verb, "fill", 5).Concat(Say(Tok.Verb, "decorate", 5)).ToArray(), "fill the table with cups", "decorate the table");
            E("In a row, grid or circle", "Arranges several things neatly.", W("in a row, in a line, in 2 rows, in 3 columns, in a grid, in a circle, side by side"), "add 6 chairs in 2 rows", "add 8 trees in a circle", "add 9 cubes in a grid");
            E("Whole scenes", "Builds a ready-made scene. You can add to it in the same sentence.", Recipes.Steps.Keys.ToArray(), "build a farm", "make a living room with a red sofa", "build a city at night");

            section = "Change things";
            E("Move", "To a place, or by a distance in a direction.", Say(Tok.Verb, "move"), "move the sofa next to the table", "move the car 2 meters left", "put the chair behind the table");
            E("Rotate", "Turns it by an angle; 90 degrees if you don't say.", Say(Tok.Verb, "rotate").Concat(new[] { "clockwise", "counterclockwise", "half a turn", "turn it around" }).ToArray(), "rotate the sofa 45 degrees", "turn the car around");
            E("Face", "Points it at something. A road is faced squarely, and a building turns its door to it.", Say(Tok.Face, ""), "turn the chair to face the sofa", "make the sofa face the camera", "make the houses face the road");
            E("Doors", "Every building has its door in the middle of its front, so \"the door\" works as a place and as a direction.", W("the door of, its entrance, on each side of the door, facing the wrong way, turn it around so the door is on the other side"), "add a house and put a bush on each side of the door", "add a road and a house and make the door face the road");
            E("Tidy up a town", "Lines the buildings up on both sides of the road with their doors to it. The road grows when they need more room.", W("organize the city, tidy up the town, line the buildings up along the road, make the village neater"), "build a town and organize it", "add a road and 6 houses then organize the houses");
            E("Flip", "Turns it upside down.", Say(Tok.Verb, "flip"), "flip the table");
            E("Tip over", "Lays it on its side.", Say(Tok.Verb, "tip"), "knock over the lamp");
            E("Stand up", "Puts it upright again.", Say(Tok.Verb, "upright"), "tip the lamp over and stand it up again");
            E("Bigger, smaller", "Changes the size.", Say(Tok.Compare, "1.3", 6).Concat(Say(Tok.Verb, "grow", 5)).Concat(Say(Tok.Verb, "shrink", 5)).Concat(new[] { "twice as big", "half the size", "50 percent" }).ToArray(), "make the car bigger", "make the house twice as big", "shrink the sofa");
            E("Floors", "Buildings can have 1 to 150 floors. From 14 floors on they are glass towers.", W("floors, stories, storeys, levels"), "add a 12 floor building", "add a building and make it 20 floors tall");
            E("Different heights and sizes", "Gives every one another size.", W("different heights, different sizes"), "add 4 buildings and make them different heights");
            E("Length", "Roads, railways, walkways, fences and walls can be any length.", W("longer, shorter, very long, extend, 30 meters long"), "make the road longer", "add a road 40 meters long");
            E("Lanes", "Roads can have 1 to 24 lanes; every vehicle keeps to one. What stands beside the road moves back when it gets wider.", W("4 lanes, wider, narrower, one more lane, twice as wide"), "make the road 4 lanes wide", "make the road wider");
            E("Bike lanes", "A green cycle lane along both edges of a road.", W("bike lanes, cycle lanes, without bike lanes"), "add bike lanes to the road", "remove the bike lanes");
            E("Into the ground", "Slides something down, so the rest of it goes on underground, or back up.", W("sink, bury, lower it 2 meters, push it into the ground, raise it back up"), "sink the building 3 meters", "lower the building 2 meters into the ground");
            E("By hand", "Drag anything with the mouse to move it. The wheel turns it while you hold it; Shift and dragging up or down changes its height. The buttons above the command box do the same for what you clicked.", W("drag, wheel, Shift and drag"), "undo");
            E("Colour", "Any of the colours below, or a shade darker or lighter.", Say(Tok.Verb, "color", 8).Concat(new[] { "darker", "lighter" }).ToArray(), "paint the car blue", "make the chair the same color as the sofa", "paint the trees different colors");
            E("Copy", "Makes more of the same.", Say(Tok.Verb, "duplicate"), "copy the car twice", "duplicate the house on the other side of the road");
            E("Swap", "Two things trade places.", Say(Tok.Verb, "swap", 8), "swap the sofa and the table");
            E("Replace", "Turns it into another object.", Say(Tok.Verb, "replace", 5).Concat(new[] { "turn it into" }).ToArray(), "replace the lamp with a vase", "turn the car into a bus");
            E("Match", "Makes sizes, heights or colours agree.", W("same size as, as tall as, match, each one bigger than the last"), "make the chair as tall as the lamp", "add 4 cubes and make each one bigger than the last");
            E("Spread out, bring together", "Changes the space between things.", W("spread out, further apart, closer together, 3 meters apart"), "spread the trees out", "move the trees closer together");
            E("Delete", "Removes things.", Say(Tok.Verb, "delete"), "delete the lamp", "remove everything except the house");
            E("Undo, redo", "Goes back or forward one instruction, as often as you like.", Say(Tok.Verb, "undo", 6).Concat(Say(Tok.Verb, "redo", 2)).ToArray(), "undo");
            E("Correct yourself", "Fixes the last instruction instead of adding to it.", W("no i meant, i mean, no wait"), "add a table then no i meant a desk");

            section = "Say where";
            E("On, under", "On top of something, or beneath it.", Say(Tok.Rel, "On", 8).Concat(Say(Tok.Rel, "Under", 4)).ToArray(), "put a vase on the table", "add a cat under the table");
            E("Left, right, front, behind", "A side of something, with a distance if you want.", W("left of, right of, in front of, behind, 3 meters behind"), "add a tree 3 meters behind the house", "add a lamp to the left of the sofa");
            E("Next to", "Close beside it.", Say(Tok.Rel, "Near"), "add a plant next to the sofa");
            E("Between", "In the middle of two things, or in every gap of a row.", Say(Tok.Rel, "Between"), "put a plant between the sofa and the table", "add 5 trees in a row and add a bush between each tree");
            E("Around", "Spread round it.", Say(Tok.Around, ""), "add 4 stools around the table");
            E("Along", "Beside a road, path, fence or wall, for its whole length.", Say(Tok.Along, "", 10), "add street lights along the road", "add trees along both sides of the road");
            E("Both sides, each side", "One lot on each side.", Say(Tok.Both, "", 8), "put houses on both sides of the road", "add a long road with 3 buildings on each side");
            E("Other side, opposite", "Across the road or table from what is there.", W("across from, opposite, on the other side of, across the street"), "move the house across the road", "add a chair and add another one on the other side");
            E("Every few metres", "Sets the spacing.", W("every 4 meters, 3 meters apart"), "add a street light every 5 meters along the road", "add 4 trees in a row 3 meters apart");
            E("Corner, wall, middle", "Places in the room itself.", W("in the corner, front left corner, against the wall, in the middle"), "move the sofa to the back left corner", "put the lamp in the middle of the room");
            E("At the end", "Where a road or path stops.", W("at the end of, at both ends of"), "add a tree at the end of the road");
            E("On each corner", "The four corners of a junction, a table or the scene.", W("on each corner, on every corner, one on each corner"), "add a table and put a cup on each corner of the table");
            E("In or behind a scene", "A ready-made scene works like one big object.", W("in the park, behind the park, around the park, in the forest"), "add a house in the forest");

            section = "Say which one";
            E("It, them", "What you just talked about, or the object you clicked.", W("it, them, that, those, the copies, the other one"), "add a chair and paint it green", "add 3 stools then move them next to the sofa");
            E("By look or number", "Colour, size, number or order.", W("the red one, the biggest, tree 2, the first, the second, the last, the left one"), "make tree 2 smaller", "delete the red car", "make the last tree bigger");
            E("First few, last few, middle, the rest", "Part of a row, counted in the order you added them.", W("the first two, the last three, the middle one, the rest, the others"), "add 5 cubes in a line and stack the first two", "add 3 houses in a row and paint the middle house red");
            E("Whole families", "Everything of one kind.", W("the animals, the vehicles, the furniture"), "add some animals and make the animals bigger");
            E("By place", "Where it stands.", W("the lamp on the table, the tree behind the house"), "delete the lamp on the table");
            E("Every, each, all", "All of them, one by one.", W("every, each, all, both, everything"), "put a rock next to every tree", "paint all the trees yellow");
            E("Except", "Leaves something out.", Say(Tok.Except, "", 6), "delete everything except the house and the road");
            E("One of them", "Picks any one.", W("one of the, one of them"), "make one of the trees red");

            section = "Roads and paths";
            E("Path up to something", "A walkway from the road to the door. Buildings step back to make room.", Say(Tok.Lead, "", 8), "add a walkway from the road to the house", "add 3 houses along the road with a walkway up to each house");
            E("Connect", "Joins things with a path or a road.", Say(Tok.Link, "", 6).Concat(new[] { "connect them with a path" }).ToArray(), "connect the house to the road with a walkway");
            E("Path through", "Runs right across the scene.", W("going through, through the middle of"), "add a path going through the scene");
            E("Crossings and bridges", "Lie across a road or a pond.", W("crosswalk, zebra crossing, bridge over"), "add a crosswalk across the road", "add a bridge over the road");
            E("Junction", "A second road cuts the first one and joins it.", W("add another road crossing it, add a crossroad, at the intersection"), "add a road and add another road crossing it");

            section = "Sky, ground and light";
            E("Time of day", "Changes the sun, sky and lamps.", W("day, night, morning, sunset, dusk, noon, midnight"), "make it night", "make it a foggy morning");
            E("Weather", "Rain leaves puddles, snow settles on roofs.", W("rain, snow, fog, storm, cloudy, sunny, clear sky"), "let it snow", "make it a stormy night");
            E("Ground", "What everything stands on.", W("grass, wood, stone, sand"), "change the ground to sand");
            E("Lights", "Every lamp at once.", W("turn on the lights, turn off the lights"), "turn off the lights");

            section = "Walk, ask and save";
            E("Look", "Moves the camera. You can also drag with the right mouse button and use the wheel.", W("zoom in, zoom out, show me, look at, focus on, from above, from the left, show me everything"), "zoom in", "show me the scene from above", "show me everything");
            E("Walk inside", "Go into the world on foot. Everything you say still works in there, and \"in front of me\" is where you look.", W("walk around, let me walk inside, explore, go to the house, stop walking"), "let me walk inside the world", "take me to the house");
            E("Ask", "Counts, finds or lists things.", W("how many, where is, what is, what color is"), "how many trees are there", "where is the sofa");
            E("Again", "Repeats the last instruction, on something else if you like.", W("again, one more time, do the same to, same thing for"), "make the car bigger and again", "paint the sofa green and do the same to the table");
            E("Save, load, clear", "Keeps a scene under a name.", W("save as, load, clear the scene"), "save as my town", "clear the scene");

            section = "All in one sentence";
            E("Join with \"and\", \"then\" or commas", "Any of these can be combined. Whatever \"it\" or \"each\" stands for carries on through the sentence.", W("and, then, after that, with, having, each with"),
                "move and rotate the house and duplicate it on both sides of the road having a walkway up to each house with streetlights on each side of the walkway",
                "add a long road with 3 houses on each side and a walkway to each house and a mailbox next to each walkway",
                "add 3 desks in a row then put a laptop on every desk and a chair behind each one and paint the chairs blue",
                "make the car bigger and blue and rotate it 90 degrees and move it 3 meters to the right",
                "make a park with a pond in the middle and benches around it and a path going through it at sunset");
        }

        /// <summary>The same guide as a document.</summary>
        public static string Markdown()
        {
            var sb = new StringBuilder("# What you can say\n\nThis file is written by the program itself from the word tables it uses (`Core/Guide.cs`), and a test runs every example. The same guide opens inside the app with the Guide button or F2.\n\nSmall spelling mistakes are fine, and so are polite extras such as \"can you\" or \"please\".\n");
            string last = null;
            foreach (var e in Keywords)
            {
                if (e.Section != last) sb.Append("\n## ").Append(last = e.Section).Append("\n");
                sb.Append("\n**").Append(e.Title).Append("**: ").Append(e.What).Append("  \nWords: ").Append(string.Join(", ", e.Words)).Append("\n\n");
                foreach (var x in e.Examples) sb.Append("- `").Append(x).Append("`\n");
            }
            sb.Append("\n## Colours\n\n").Append(string.Join(", ", Catalog.Colors.Keys)).Append(", random colors\n\n## Objects (").Append(Catalog.Types.Count).Append(")\n\nOther names that work are in brackets.\n");
            foreach (var g in Catalog.Groups) sb.Append("\n**").Append(g.Name).Append("**: ").Append(string.Join(", ", g.Ids.Select(id => { var also = Catalog.Get(id).Synonyms.Take(5).ToArray(); return id + (also.Length > 0 ? " (" + string.Join(", ", also) + ")" : ""); }))).Append("\n");
            return sb.ToString();
        }
    }
}
