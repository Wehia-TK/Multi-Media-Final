using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace SceneSpeak.Core
{
    /// <summary>Words that combine other words: lists of actions, paths, repetition, matching and walking around.</summary>
    public static partial class Lexicon
    {
        static void Combining()
        {
            // Doors and facing: words the everyday rules write (see EverydayDoors), so a door means the building it belongs to.
            Map(Tok.Verb, "tidyup", "tidyup"); Map(Tok.Generic, "Buildings", "doorfront", "doorfronts"); Map(Tok.Face, "fix", "face properly"); Map(Tok.Face, "alike", "face alike"); Map(Tok.Ask, "facing", "whichway");
            Map(Tok.Rel, "Door", "doorside of", "doorsides of", "doorleft of", "doorright of");
            // Paths and connections.
            Map(Tok.Lead, "", "up to", "leading to", "leading up to", "that leads to", "that leads up to", "which leads to", "that goes to", "that goes up to", "going to", "going up to", "leads to", "running to", "running up to", "reaching", "all the way to", "all the way up to", "to get to", "toward the front of", "to the front door of", "to the door of", "up to the door of", "up to the front door of", "up to the front of", "to the entrance of");
            Map(Tok.Verb, "connect", "connect", "link", "join", "connect up", "link up", "join up", "bridge between", "make a path between", "make a path from");
            Map(Tok.Link, "", "connecting", "linking", "joining", "that connects", "that connect", "which connects", "that links", "that joins", "to connect");
            Map(Tok.Along, "", "along", "alongside of", "all along", "along the side of", "along the edge of", "lining", "down the length of", "along the length of", "running along", "along one side of", "that runs along", "all the way along", "down along", "all the way down");
            Map(Tok.Both, "", "along both sides of", "along each side of", "along either side of", "down both sides of", "lining both sides of", "each side of", "to each side of", "at both sides of", "at each side of", "on the two sides of", "on both the sides of", "along both sides", "along each side", "on every side of", "on both its sides", "on both sides of the", "to both sides", "to either side of", "from both sides of", "flanking");

            // Repetition.
            Map(Tok.Num, "2", "twice", "two times"); Map(Tok.Num, "3", "thrice");
            Map(Tok.Copies, "", "copies of", "copy of", "duplicates of", "clones of", "more copies of", "more of", "copies", "duplicates", "clones");
            Map(Tok.Pron, "it", "the copy", "the new one", "the duplicate", "the clone", "the copied one", "the same one", "the original", "the original one");
            Map(Tok.Pron, "them", "the copies", "the new ones", "the duplicates", "the clones", "each one", "every one", "each of those", "each of these", "every one of them", "the lot", "both of those", "both of these", "the two of them", "the three of them", "the group", "the whole group");
            Map(Tok.Pron, "one", "one of them", "one of those", "one of these", "any of them", "any one of them", "either of them", "either one");
            Map(Tok.Verb, "mirror", "reflect"); Map(Tok.Verb, "same", "do the same for", "do the same to", "do the same with", "do the same thing for", "do the same thing to", "do the same thing with", "same for", "same thing for", "same thing to", "same thing with", "the same for", "the same to", "do that to", "do that for", "do this to", "do this for", "repeat that for", "repeat this for", "repeat that with", "repeat that on", "do it for", "do it to", "and the same for", "same with", "same goes for", "do likewise for");
            Map(Tok.Verb, "meant", "i meant", "i mean", "i actually meant", "i meant to say", "i was talking about", "correction");

            // Sizes relative to other things.
            Map(Tok.As, "1", "as tall as", "as big as", "as large as", "as high as", "as wide as", "as small as", "as long as", "the same size as", "same size as", "the same height as", "same height as", "the same length as", "same length as", "the same scale as", "equal to", "the size of a", "the height of", "match the size of", "match the height of", "to the same size as", "to the same height as");
            Map(Tok.As, "2", "twice as big as", "twice as tall as", "twice as large as", "twice as high as", "twice the size of", "twice the height of", "double the height of", "two times bigger than", "twice as long as"); Map(Tok.As, "3", "three times as big as", "three times as tall as", "three times the size of", "three times bigger than", "triple the size of"); Map(Tok.As, "0.5", "half as big as", "half as tall as", "half the size of", "half the height of", "half as high as");
            Map(Tok.As, "1.3", "bigger than", "larger than", "taller than", "higher than", "a bit bigger than", "slightly bigger than", "a little bigger than", "a bit taller than", "longer than"); Map(Tok.As, "1.8", "much bigger than", "way bigger than", "much taller than", "way taller than", "a lot bigger than"); Map(Tok.As, "0.75", "smaller than", "shorter than", "a bit smaller than", "slightly smaller than", "lower than", "a bit shorter than"); Map(Tok.As, "0.5", "much smaller than", "way smaller than");
            Map(Tok.As, "same", "the same size", "the same height", "same size", "same height", "the same size as each other", "the same height as each other", "equal in size", "equal size", "all the same size", "equally big", "equally tall", "the same scale", "uniform");
            foreach (var last in new[] { "the last", "the last one", "the previous", "the previous one", "the one before", "the one before it", "the next", "the next one" })
            { var up = last.Contains("next") ? "0.8" : "1.25"; var down = last.Contains("next") ? "1.25" : "0.8"; Map(Tok.Ladder, up, "bigger than " + last, "larger than " + last, "taller than " + last); Map(Tok.Ladder, down, "smaller than " + last, "shorter than " + last); }
            Map(Tok.Ladder, "1.25", "in increasing size", "in ascending size", "getting bigger", "getting taller", "from small to big", "from smallest to biggest", "from small to large", "from short to tall", "in order of size", "increasingly bigger", "progressively bigger", "gradually bigger", "gradually taller"); Map(Tok.Ladder, "0.8", "in decreasing size", "getting smaller", "from big to small", "from biggest to smallest", "from tall to short", "progressively smaller", "gradually smaller");
            Map(Tok.Lanes, "car", "lane", "lanes", "car lane", "car lanes", "traffic lane", "traffic lanes", "driving lanes", "laned", "road lanes");
            Map(Tok.Lanes, "bike", "bike lane", "bike lanes", "bicycle lane", "bicycle lanes", "cycle lane", "cycle lanes", "cycling lane", "cycling lanes", "biking lanes", "biking lane", "bike path", "bike paths", "cycle path", "cycle paths", "bicycle path", "bicycle paths", "cycleway", "cycleways", "cycle track", "cycle tracks", "lane for bikes", "lanes for bikes", "lane for bicycles", "lanes for bicycles", "a lane for bikes", "bike tracks", "bikes lane", "bikes lanes");
            Map(Tok.Unit, "x", "times wider", "times as wide", "times the width", "times its width"); Map(Tok.Compare, "1.8", "much wider", "way wider", "a lot wider", "far wider"); Map(Tok.Compare, "1.3", "a bit wider", "a little wider", "slightly wider", "not wide enough", "too narrow"); Map(Tok.Compare, "0.75", "narrower", "a bit narrower", "a little narrower", "too wide", "less wide"); Map(Tok.Compare, "0.5", "much narrower", "half as wide", "half the width"); Map(Tok.Compare, "3", "three times wider", "three times as wide", "triple the width"); Map(Tok.Compare, "2", "two times wider", "two times as wide", "double the width"); Map(Tok.Size, "0.7", "narrow"); Map(Tok.Size, "1.8", "very wide", "really wide", "super wide");
            Map(Tok.Compare, "2", "twice as tall", "twice as high", "twice as wide", "two times as tall", "2 times as tall", "double the height", "twice the height"); Map(Tok.Compare, "0.5", "half as tall", "half as high", "half as wide", "half the height"); Map(Tok.Compare, "3", "three times as tall", "three times as big", "three times as high", "3 times as tall", "3 times as big", "three times the size");
            Map(Tok.Compare, "1.3", "even bigger", "even larger", "even taller", "bigger still", "a tad bigger", "a touch bigger", "a bit taller", "a little taller", "slightly taller"); Map(Tok.Compare, "0.75", "even smaller", "even shorter", "smaller still", "a tad smaller", "a bit shorter", "a little shorter", "slightly shorter"); Map(Tok.Compare, "1.8", "much taller", "way taller", "a lot taller");
            Map(Tok.Size, "1.8", "super tall", "very tall", "really tall", "extra big"); Map(Tok.Size, "0.7", "medium small", "smaller sized");

            // Directions seen from the object or from the person walking.
            Map(Tok.Reverse, "", "the other way", "the other way around", "the other way round", "the other direction", "the opposite direction", "the opposite way", "in the opposite direction", "in the other direction", "completely around");
            Map(Tok.Dir, "me", "me", "the camera", "the viewer", "the user", "at me", "at the camera", "toward the camera", "towards the camera", "to the camera", "my way", "us");
            Map(Tok.Face, "", "look at", "stare at", "looking toward", "to look toward", "facing toward", "to stare at", "be facing", "oriented towards", "oriented toward", "pointed at", "aimed at");
            foreach (var x in new[] { ("front", new[] { "in front of me", "before me", "ahead of me", "where i'm looking", "where i am looking", "where i look", "in my view", "straight ahead", "right in front of me", "opposite me" }), ("back", new[] { "behind me", "at my back", "right behind me" }), ("left", new[] { "to my left", "on my left", "on my left side", "left of me" }), ("right", new[] { "to my right", "on my right", "on my right side", "right of me" }), ("near", new[] { "next to me", "beside me", "near me", "close to me", "by me", "around me", "where i am", "where i'm standing", "where i stand", "at my position" }) })
                Map(Tok.Rel, "Viewer " + x.Item1, x.Item2);
            Map(Tok.Rel, "Toward", "closer to the middle", "closer to the center", "closer to the centre", "nearer to the middle", "nearer the middle", "nearer the center", "towards the middle", "towards the center", "towards the centre", "toward the middle", "toward the center", "more to the middle", "more central");

            // More ways to say where.
            Map(Tok.Rel, "On", "on the roof of", "on the top of", "parked on", "parked in", "in the bed of", "floating on", "floating in", "swimming in", "standing in", "up on top of"); Map(Tok.Rel, "Roof", "on the roof", "onto the roof", "on top of the roof", "on the rooftop");
            Map(Tok.Rel, "Near", "leaning on", "leaning against", "attached to", "parked next to", "parked beside", "parked by", "parked near", "waiting at", "waiting by", "standing next to", "standing by", "standing beside", "standing at", "sitting next to", "sitting by", "sitting at", "just beside", "somewhere near", "not far from", "a short way from", "outside", "outside of", "at the entrance of", "at the edge of", "by the edge of");
            foreach (var pre in new[] { "in", "on", "at", "to" }) foreach (var which in new[] { "each corner", "every corner", "the corners", "all corners", "all the corners", "all four corners", "the four corners", "all 4 corners", "the 4 corners" }) foreach (var of in new[] { "", " of" }) Map(Tok.Rel, "Corners", pre + " " + which + of);
            Map(Tok.Rel, "Ends", "at both ends of", "at each end of", "at either end of", "on both ends of", "on each end of", "at the two ends of", "at the ends of", "to both ends of", "both ends of");
            foreach (var pre in new[] { "in", "into", "to", "at" }) foreach (var which in new[] { "the opposite ", "an opposite ", "the diagonally opposite " }) Map(Tok.Rel, "Corner", pre + " " + which + "corner"); foreach (var pre in new[] { "in", "into", "to", "at" }) foreach (var which in new[] { "the other ", "another ", "the next ", "a different ", "the remaining ", "any " }) Map(Tok.Rel, "Corner", pre + " " + which + "corner");
            Map(Tok.Rel, "End", "at the end of", "at the start of", "at the beginning of", "at the foot of", "at one end of", "at the far end of", "at the entrance to");
            Map(Tok.Rel, "InFront", "directly in front of", "right in front of", "just in front of", "parked in front of", "standing in front of"); Map(Tok.Rel, "Behind", "directly behind", "parked behind", "standing behind", "at the rear end of", "out behind"); Map(Tok.Rel, "Above", "going over", "crossing over", "that goes over", "spanning", "stretching over", "that crosses", "crossing", "to cross");
            Map(Tok.Rel, "Between", "in between the", "right between", "halfway between", "half way between", "in the gap between", "in the gaps between", "in the space between", "midway between"); Map(Tok.Rel, "Between", "between");
            Map(Tok.NotOn, "across", "on the other side", "on the opposite side", "across from it", "to the other side", "to the opposite side", "over to the other side", "on the far side of", "on the other end of");
            Map(Tok.With, "", "that have", "which have", "decorated with", "surrounded with", "fitted with", "furnished with", "equipped with", "and having", "with there being", "that includes"); Map(Tok.With, "fill", "full of", "filled with", "covered with", "covered in", "loaded with", "topped with", "packed with", "stocked with", "stacked with");
            Map(Tok.Around, "", "all the way around", "right around", "going around", "that goes around", "that surrounds", "which surrounds", "enclosing", "on all sides of", "on every side of", "around the outside of");

            // Spacing.
            Map(Tok.Verb, "spread", "space out", "spread apart", "space apart", "move apart", "spread further apart", "pull apart", "separate", "give more space to", "give more room to", "add space between", "put more space between", "leave space between"); Map(Tok.Verb, "closer", "bring together", "bring closer together", "move together", "move closer together", "push together", "squeeze together", "bunch together", "tighten up");
            Map(Tok.Layout, "Scatter", "all around", "all around the place", "in different places", "in various places", "dotted around", "dotted about", "sprinkled around", "spread all over", "spread around the room", "here and there around the scene");
            Map(Tok.Layout, "Row", "lined up in a row", "all in a row", "in a long row", "one after another", "one after the other", "one behind the other", "in series", "next to each other in a row", "in single line"); Map(Tok.Layout, "=Row", "a row of", "a line of", "lines of", "a column of");

            // Fences, walking and undo.
            Map(Tok.Verb, "fence", "box in", "put up a fence around", "build a fence around", "put a fence around", "add a fence around"); Map(Tok.Verb, "surround", "enclose", "border with");
            Map(Tok.Verb, "walk", "walk around", "walk inside", "walk through", "walk in", "go inside", "go in", "step inside", "step in", "enter", "enter the world", "enter the scene", "enter the city", "explore", "explore the world", "explore the scene", "explore the city", "explore it", "start walking", "let me walk", "let me walk around", "let me in", "i want to walk", "i want to walk around", "i want to walk inside", "first person", "first person mode", "first person view", "walk mode", "walking mode", "walk inside the world", "walk inside the scene", "walk around the world", "walk around the scene", "walk around the city", "walk around in it", "walk through the world", "walk through the scene", "walk through it", "walk through the city", "walk around it", "take a walk", "go for a walk", "put me in the scene", "put me inside", "take me inside", "take me to", "bring me to", "walk me to", "walk to", "walk up to", "walk over to", "walk towards", "walk toward", "go up to", "go over to", "go near", "visit", "let me go to", "i want to go to", "teleport me to", "teleport to", "drop me in", "street view", "visit", "look around", "roam", "roam around", "wander around", "tour");
            Map(Tok.Verb, "stopwalk", "stop walking", "go back up", "back up", "stop walking around", "go back to building", "back to building mode", "view from above", "exit walk mode", "leave walk mode", "exit", "leave the world", "leave the scene", "exit the world", "exit the scene", "stop exploring", "go outside", "get out", "take me out", "get me out", "back to the editor", "fly", "bird's eye view", "birds eye view", "top view", "overview", "zoom out", "back to building", "quit walking", "third person");
            Map(Tok.Verb, "undo", "undo the last one", "undo last", "undo my last", "undo the last", "undo the last step", "undo the last change", "undo that last", "scratch that", "take it back", "forget that", "forget it", "put it back the way it was", "put it back like it was", "that's not what i meant", "thats not what i meant", "not that");
            Map(Tok.Verb, "add", "i also want", "i also need", "we also need", "make sure there is", "make sure there are", "let's add", "let's put", "lets add", "lets have", "bring out", "put me", "throw down", "plop down", "slap down", "place down", "stick up", "hang up", "build up", "have there be", "there's also", "i would also like", "i'd also like"); Map(Tok.Verb, "help", "what can i do", "how does this work", "how do i use this", "show me the guide", "open the guide", "guide", "keywords", "list the keywords", "show keywords", "show the keywords", "what objects are there", "what objects do you have", "what objects can i add", "list objects", "show objects", "list all objects", "commands", "show commands");
            Map(Tok.Be, "have", "has", "have", "needs", "need", "should have", "must have", "could use", "should get", "needs to have", "has to have", "gets", "comes with");
            Map(Tok.Lead, "through", "through", "going through", "that goes through", "passing through", "running through", "right through", "leading through");
            Fill("to form a pile", "to form a tower", "to form a stack", "to make a pile", "to make a tower", "to make a stack", "into a pile", "into a tower");
            string[] few = { "2", "3", "4", "5", "6", "two", "three", "four", "five", "six" };
            foreach (var n in few) foreach (var how in new[] { "in", "into" }) foreach (var kind in new[] { "rows", "columns", "lines" }) Map(Tok.Layout, "Grid", how + " " + n + " " + kind);
            Map(Tok.Layout, "=Grid", "rows of", "columns of");
            Map(Tok.To, "", "back to", "over to", "so that they are", "so they are", "so that it is", "so they're");
        }

        static readonly Regex Chat = new Regex(@"^\s*(?:(?:ok|okay|k|great|perfect|nice|nice one|good|good job|awesome|cool|alright|all right|wow|yes|yep|yeah|yup|sure|hmm+|umm*|uh+|oh|ah|haha|lol|amazing|excellent|beautiful|love it|i love it|i like it|looks good|looks great|looks nice|thanks|thank you|now|and|also|then|next|so|wait|actually|sorry|oops|my bad|no wait|no no|no actually|hey|hi|hello|please|right|great job|well done|that's great|thats great|that's nice|that's good|that's perfect|finally|lastly|first|firstly|first of all|to start|let's see|lets see|alternatively)(?=[\s,.!;:-]+\S))[\s,.!;:-]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex No = new Regex(@"^\s*(?:no|nope|nah)(?:[,.!;:-]+\s*|\s+(?=i\b|make\b|not\b|put\b|move\b|it\b|the\b|that\b|wait\b|turn\b|add\b|use\b|change\b|a\b))", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>Drops what people say before the actual request: "ok great, now ...", "no wait, ...".</summary>
        static string TrimChat(string text)
        {
            text = text ?? "";
            for (int i = 0; i < 8; i++)
            {
                var m = Chat.Match(text); if (!m.Success) m = No.Match(text);
                if (!m.Success || m.Length == 0 || m.Length >= text.Length) break;
                var word = m.Value.Trim().TrimEnd(',', '.', '!', ';', ':', '-').ToLowerInvariant(); var rest = text.Substring(m.Length).TrimStart().ToLowerInvariant();
                // "first chair", "right of the sofa", "good" can start something that matters.
                if ((word == "first" || word == "right" || word == "next" || word == "beautiful") && !m.Value.Contains(",")) break;
                if (word == "now" && rest.StartsWith("undo")) { text = text.Substring(m.Length); continue; }
                text = text.Substring(m.Length);
            }
            return text;
        }
    }
}
