using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SceneSpeak.Core
{
    public enum Tok { Word, Verb, Rel, Noun, Color, Size, Det, Num, Conj, Pron, All, Layout, Dir, Unit, Ordinal, To, By, Compare, Spin, Face, Around, With, Generic, Not, Pose, Gone, Be, Scene, Room, Both, Same, Except, Bit, Ask, Copies, Mutual, Floors, Stop, NotOn, Lead, Along, As, Ladder, Reverse, Link, Lanes, End }

    public struct Token
    {
        public Tok Kind; public string Text, Value; public float Number; public bool Plural;
        public override string ToString() => Kind + ":" + Text;
    }

    /// <summary>Turns raw text into typed tokens: longest phrase first, then plurals, then one-typo correction.</summary>
    public static partial class Lexicon
    {
        static readonly Dictionary<string, Token> Phrases = new Dictionary<string, Token>();
        static readonly HashSet<string> Fillers = new HashSet<string>();
        static int longest = 1;
        static readonly Dictionary<string, string> singular = new Dictionary<string, string>();

        /// <summary>The name used for an object when it is more particular than its type, in the singular; otherwise null.</summary>
        public static string NameOf(Token t) { var n = singular.TryGetValue(t.Text, out var one) ? one : t.Text; return n == t.Value || n.StartsWith("main ") || n.StartsWith("side ") && n != "side walk" && n != "side table" ? null : n; }

        static void Map(Tok kind, string value, params string[] phrases)
        {
            foreach (var p in phrases)
            {
                Phrases[p] = new Token { Kind = kind, Text = p, Value = value };
                longest = Math.Max(longest, p.Split(' ').Length);
            }
        }

        static void Fill(params string[] phrases) { foreach (var p in phrases) { Fillers.Add(p); longest = Math.Max(longest, p.Split(' ').Length); } }

        static Lexicon()
        {
            Fill("please", "can you", "could you", "would you", "will you", "kindly", "hey", "ok", "okay", "just", "also", "now", "for me", "for us", "thanks", "thank you",
                 "to the scene", "in the scene", "into the scene", "to my scene", "in the room", "to the room", "into the room", "of the room", "of the scene", "here", "there",
                 "so that", "exactly", "directly", "right now", "that is", "that's", "that are", "which is", "which are", "colored", "coloured", "it to be", "let's", "lets",
                 "go ahead and", "try to", "i'd like you to", "i want you to", "side of", "um", "uh", "back again", "clockwise",
                 "maybe", "perhaps", "how about", "what about", "i think", "i guess", "actually", "well", "so", "pls", "plz", "kinda", "sort of", "kind of", "basically", "just go", "then please", "can we", "could we", "shall we", "should we", "we should",
                 "you should", "i'd love you to", "i need you to", "i'd like to", "i would like to", "i want to", "i wanna", "wanna", "let me", "help me", "go", "real quick", "quickly", "nicely", "carefully", "gently", "neatly", "completely", "entirely", "totally",
                 "as well", "too", "instead", "right there", "right here", "over there", "over here", "in here", "in there", "somewhere", "look", "looks", "looking", "bright", "round shaped", "brand new", "anymore", "any more", "for once", "properly", "evenly", "literally", "hi", "hello there", "yo", "dude", "bro", "thx", "whole", "entire", "own",
                 "got any way to", "is there any way to", "is there a way to", "i'm trying to", "i am trying to", "im trying to", "time to", "it's time to", "let's go ahead and", "feel free to", "make sure to", "would you mind", "any chance you could", "do me a favor and", "can you please", "i need to",
                 "down there", "up there", "in there", "positions of", "the positions of", "position of", "the position of", "places of", "the places of", "locations of", "the locations of", "the spots of", "the object called", "object called", "the size of", "the color", "color", "colour", "colors", "colours", "hue", "in size", "size", "dimensions", "orientation", "positions", "locations", "placed", "positioned", "located", "fully furnished", "furnished", "complete", "setup", "over on", "potted", "one for me", "vertically", "horizontally", "something like", "immediately", "asap", "that i can see", "yeah");
            Fill("waiting", "playing", "parked", "sleeping", "eating", "talking", "shopping", "hanging out", "sitting", "running around", "beautiful", "pretty", "lovely", "modern", "fancy", "cozy", "comfortable", "comfy", "wonderful", "amazing", "awesome", "simple", "ordinary", "proper", "realistic", "for decoration", "as decoration", "a kind of", "if possible", "or something", "or so", "you know", "each time", "at once", "at the same time", "respectively", "of course", "in total", "altogether", "about", "roughly", "approximately");
            Map(Tok.Stop, "", "so it's", "so its", "so it is", "so that it's", "so that it is", "so that it", "so it", "because", "until", "till", "while", "whilst", "since", "to make it", "but keep", "but leave", "but make sure", "in order to", "like this one", "like that one", "like the other one", "as if", "without", "to fill the space", "to fill the room", "to fill");
            Map(Tok.Verb, "line", "line", "border");
            foreach (var pre in new[] { "in", "into", "to", "at", "on" }) foreach (var the in new[] { "the ", "that ", "a " }) foreach (var z in new[] { "", "back ", "front ", "top ", "bottom ", "far ", "near ", "rear ", "upper ", "lower ", "far off " }) foreach (var x in new[] { "", "left ", "right " }) foreach (var of in new[] { "", " of the room", " of the scene", " of the stage", " of the map" })
                if (z + x != "" || of != "") Map(Tok.Rel, "Corner", $"{pre} {the}{z}{x}corner{of}");
            foreach (var v in new[] { "different", "varying", "various", "random", "varied" }) foreach (var n in new[] { "floors", "floor levels", "heights", "sizes", "numbers of floors", "number of floors", "floor counts", "levels", "floor numbers", "amounts of floors" }) Map(Tok.Floors, "*", v + " " + n);

            Map(Tok.Verb, "add", "add", "create", "spawn", "insert", "generate", "build", "draw", "i want", "i need", "i'd like", "i would like", "give me", "show me", "there is", "there are",
                "there's", "we need", "let there be", "bring in", "plant", "drop in", "include", "have", "add in",
                "get", "get me", "bring me", "make me", "build me", "find me", "draw me", "create me", "fetch", "fetch me", "we could use", "i could use", "i'd love", "i would love", "i'd love to see", "i'd like to see", "i want to see", "can i have", "can i get", "could i have", "could i get", "could we get", "can we get", "can we have", "could we have", "may i have",
                "let's have", "let's get", "let me have", "let me see", "there should be", "there needs to be", "there must be", "set up", "throw in", "pop in", "put in", "stick in", "construct", "produce", "introduce", "install", "make room for", "whip up", "slap in", "render", "design", "assemble", "erect", "park", "toss in", "chuck in", "put up", "put down", "we want", "gimme", "give us", "start with", "need", "want", "summon", "conjure up", "conjure", "model");
            Map(Tok.Verb, "put", "put", "place", "set", "position", "drop", "stick", "lay", "stand", "hang", "leave", "throw", "toss", "chuck", "pop", "rest", "balance", "slap", "plop", "plonk", "seat", "sit", "fit", "tuck", "squeeze");
            Map(Tok.Verb, "make", "make", "turn", "change", "transform", "convert");
            Map(Tok.Verb, "flip", "flip", "flip over", "overturn", "upend", "invert", "turn over", "capsize", "flip around", "reverse", "turn upside down", "do a flip with");
            Map(Tok.Verb, "tip", "tip", "tip over", "knock over", "knock down", "knock", "topple", "push over", "kick over", "kick", "tilt", "lay down", "lie down", "tumble");
            Map(Tok.Verb, "upright", "stand up", "straighten", "straighten up", "straighten out", "set upright", "right the", "unflip", "un flip", "pick up", "prop up", "pick back up");
            Map(Tok.Verb, "surround", "surround", "encircle", "ring", "enclose", "circle", "encompass", "wrap", "fill the area around", "fill the space around", "fill in around", "fill around");
            Map(Tok.Verb, "fill", "fill", "fill up", "cover", "cover up", "crowd", "pack", "load up", "flood", "populate", "litter"); Map(Tok.Verb, "decorate", "decorate", "furnish", "dress up", "top", "garnish", "equip", "liven up", "spruce up");
            Map(Tok.Verb, "flank", "flank", "frame"); Map(Tok.Verb, "stack", "stack", "stack up", "pile", "pile up", "heap"); Map(Tok.Verb, "scatter", "scatter", "sprinkle", "spread", "spread out", "strew", "disperse", "distribute", "randomize", "shuffle", "mess up");
            Map(Tok.Verb, "gather", "group", "gather", "gather up", "cluster", "bunch", "bunch up", "collect", "huddle", "tidy", "tidy up", "neaten", "neaten up", "organize neatly"); Map(Tok.Verb, "lineup", "line up", "align", "queue up", "form a line with");
            Map(Tok.Verb, "swap", "swap", "switch", "exchange", "trade", "swap around", "switch around", "interchange", "trade places between", "swap places", "switch places", "trade places", "change places", "trade spots", "swap positions", "switch positions"); Map(Tok.Verb, "replace", "replace", "substitute", "swap out", "switch out", "trade in");
            Map(Tok.Verb, "keep", "keep", "keep only", "leave only", "keep just"); Map(Tok.Verb, "center", "center", "centre"); Map(Tok.Verb, "face", "aim", "orient", "make sure that");
            Map(Tok.Verb, "repeat", "again", "do it again", "do that again", "repeat", "repeat that", "one more time", "same again", "once more", "and again"); Map(Tok.Verb, "give", "give"); Map(Tok.Verb, "match", "match");
            Map(Tok.Verb, "delete", "i don't want", "i don't need", "i dont want", "i dont need", "i no longer need", "i no longer want", "no more", "lose", "ditch", "scrap", "trash", "dump", "eliminate", "wipe out", "wipe", "nuke", "obliterate", "vaporize", "kill", "cut", "yank out", "pull out", "toss out", "throw out", "take down", "tear down", "demolish", "dismantle", "clean up", "clear away", "clear out", "we don't need", "don't need", "wipe away", "banish", "axe", "clear off", "bin the");
            Map(Tok.Pose, "UpsideDown", "upside down", "on its head", "on their heads", "on its top", "upside-down", "inverted", "legs up", "wrong way up", "flipped", "flipped over", "overturned", "bottom up", "up side down", "over on its head", "topsy turvy"); Map(Tok.Pose, "OnSide", "on its side", "on their sides", "on the side", "sideways", "tipped over", "knocked over", "fallen over", "fall over", "fall down", "fall", "toppled", "lying down", "lying on its side", "onto its side", "onto their sides", "over on its side", "to its side", "over onto its side", "to lie on its side", "lying", "horizontal");
            Map(Tok.Pose, "OnBack", "on its back", "on their backs", "on the back", "lying on its back", "onto its back", "over on its back", "onto their backs"); Map(Tok.Pose, "Upright", "upright", "right side up", "the right way up", "standing up", "standing", "on its feet", "on its legs", "back up", "straight up", "straight");
            Map(Tok.Gone, "", "out of here", "gone", "disappear", "vanish", "go away", "out of the room", "out of the scene", "out of the picture", "from the scene", "from the room", "off the scene", "from here", "out", "into the trash", "in the trash", "in the bin", "removed", "deleted", "to disappear", "to be gone", "to go", "to go away", "from existence", "out of the way please", "out of the way", "out of there", "off my scene");
            Map(Tok.Be, "", "should be", "needs to be", "has to be", "must be", "ought to be", "need to be", "is", "are", "should go", "needs to go", "belongs", "belong", "goes", "should", "needs", "should look", "would be better", "would look better", "would look good", "would look nice", "should have been", "should sit", "should stand", "should face", "has to go", "must go", "should've been", "shall be", "'s", "is to be", "has", "have to be", "should become", "could be", "can be", "needs to look", "would be nicer", "feels", "seems", "looks a bit", "is a bit", "is way", "is a little", "should move", "needs to move", "might be better", "updated to", "changed to", "painted", "set to", "updated", "changed", "adjusted to", "to become", "to look");
            Map(Tok.Room, "", "the room", "the scene", "the floor", "the ground", "the whole room", "the place", "the whole floor", "the area", "the space", "the world", "the map", "the whole place", "the environment", "the empty space", "this room", "this place");
            Map(Tok.Both, "", "on both sides of", "on either side of", "on each side of", "both sides of", "either side of", "to both sides of", "on opposite sides of", "on both sides", "on either side", "on each side");
            Map(Tok.Same, "", "same color as", "same colour as", "the same color as", "the same colour as", "match", "matching", "to match", "the color of", "the colour of", "same as"); Map(Tok.Except, "", "except", "except for", "but", "but not", "apart from", "other than", "excluding", "aside from", "besides the");
            Map(Tok.Bit, "0.5", "a bit", "a tad", "a little bit", "slightly", "a smidge", "a touch", "a hair", "somewhat", "a little way", "a bit more", "a little more", "a little further", "a bit further"); Map(Tok.Bit, "3", "a lot", "far", "way", "much", "a long way", "all the way", "a lot more", "really far");
            Map(Tok.Ask, "count", "how many"); Map(Tok.Ask, "where", "where is", "where's", "where are", "find"); Map(Tok.Ask, "color", "what color is", "what colour is", "what color are", "what colour are", "which color is"); Map(Tok.Ask, "what", "what's", "what is", "what are", "whats", "list", "describe", "what objects are", "tell me what's", "tell me what is", "what do we have", "what do i have", "which objects are", "what is there", "what's there");
            Map(Tok.Copies, "", "copies of", "copy of", "duplicates of", "clones of", "copies", "more copies of", "more of"); Map(Tok.Mutual, "", "each other", "one another", "eachother");
            Map(Tok.Floors, "", "floors", "floor", "stories", "storeys", "storey", "story", "levels", "level", "storied");
            Map(Tok.Verb, "move", "move", "shift", "slide", "push", "pull", "drag", "bring", "relocate", "nudge", "arrange", "organize", "organise", "take", "grab", "carry", "scoot", "transfer", "reposition", "send", "roll", "haul", "shove", "swing", "budge", "walk", "drive", "re arrange", "rearrange", "scooch", "yank");
            Map(Tok.Verb, "rotate", "rotate", "spin", "twist", "pivot", "swivel", "turn around", "spin around", "reorient");
            Map(Tok.Verb, "color", "paint", "color", "colour", "recolor", "recolour", "dye", "change the color of", "change the colour of", "set the color of", "make the color of", "tint", "stain", "repaint", "color in", "shade");
            Map(Tok.Verb, "delete", "delete", "remove", "erase", "destroy", "get rid of", "take away", "throw away", "take out", "discard");
            Map(Tok.Verb, "scale", "scale", "resize", "change the size of");
            Map(Tok.Verb, "grow", "enlarge", "grow", "expand", "embiggen", "upsize", "scale up", "size up", "blow up", "magnify", "upscale", "stretch", "increase the size of", "increase", "extend", "extent", "lengthen", "elongate", "prolong", "extend out", "stretch out", "increase the length of"); Map(Tok.Verb, "shrink", "shrink", "reduce", "downsize", "scale down", "size down", "minimize", "downscale", "shrink down", "reduce the size of", "decrease the size of", "decrease", "compress", "shorten", "decrease the length of", "reduce the length of");
            Map(Tok.NotOn, "across", "across", "to the other side of", "on the other side of", "over to the other side of", "to the opposite side of", "on the opposite side of"); Map(Tok.NotOn, "", "so they are not on", "so they're not on", "so that they are not on", "so that they're not on", "so they aren't on", "so that they aren't on", "so it's not on", "so its not on", "so it is not on", "so that it's not on", "so that it is not on", "so it isn't on", "so that it isn't on", "not on", "not be on", "not to be on", "so they don't block", "so it doesn't block", "so they are off", "so they're off", "so it's off", "so its off", "out of the way of", "clear of");
            Map(Tok.Verb, "double", "double", "double the size of"); Map(Tok.Verb, "halve", "halve", "halve the size of");
            Map(Tok.Verb, "duplicate", "duplicate", "copy", "clone", "make a copy of", "make another", "replicate", "make a duplicate of", "create a copy of", "add a copy of", "make a clone of", "copy and paste", "double up on");
            Map(Tok.Verb, "undo", "undo", "undo that", "undo it", "undo the last command", "go back", "revert", "take that back", "oops", "nevermind", "never mind", "undo that last one", "cancel that", "cancel", "undo the last thing", "undo my last command", "i didn't mean that", "that was wrong", "put it back how it was");
            Map(Tok.Verb, "redo", "redo", "redo that", "redo it");
            Map(Tok.Verb, "clear", "clear", "clear the scene", "clear scene", "clear everything", "clear all", "start over", "reset", "reset the scene", "empty the scene", "empty the room", "clear the room", "new scene", "start again", "start fresh", "start from scratch", "wipe the scene", "wipe the slate clean", "clean slate", "wipe everything out", "wipe it all", "delete the scene", "delete the whole scene", "empty everything", "empty it", "clear it all", "clear the whole scene", "clear the board", "clear the floor", "clean the scene", "remove everything", "delete it all", "erase it all", "blank slate", "reset everything", "clear all the objects");
            Map(Tok.Verb, "save", "save", "save the scene", "save scene", "save it", "save this", "save the scene as", "save as", "save scene as", "save it as", "save this as");
            Map(Tok.Verb, "load", "load", "load the scene", "load scene", "open", "open scene", "load the scene called");
            Map(Tok.Verb, "help", "help", "what can i say", "what can you do", "show help");
            Map(Tok.Face, "", "face", "facing", "to face", "face towards", "face toward", "look at", "to look at", "towards", "toward", "point at", "point towards", "looking at", "pointing at", "pointing to", "point to", "turned towards", "turned toward", "until it faces", "so it faces", "so that it faces", "so it's facing", "to be facing", "to point at", "facing towards", "to look towards", "look towards", "look toward", "toward the direction of"); Map(Tok.Face, "away", "face away from", "facing away from", "look away from", "to face away from", "turned away from", "turn away from");

            Map(Tok.Rel, "On", "on", "onto", "on top of", "upon", "atop", "on the top of", "resting on", "sitting on", "in the middle of", "in the center of", "in the centre of", "on the middle of", "in", "inside", "inside of", "in the centre of the top of", "over the top of", "on the surface of", "down on", "down on top of", "down onto", "flat on", "standing on", "lying on", "resting atop", "on to", "up on"); Map(Tok.Rel, "Off", "off", "off of", "down from", "down off");
            Map(Tok.Rel, "Under", "under", "underneath", "beneath", "below", "under neath", "down under", "at the bottom of");
            Map(Tok.Rel, "LeftOf", "left of", "to the left of", "on the left of", "to the left side of", "on the left side of", "at the left of", "on left of", "to left of");
            Map(Tok.Rel, "RightOf", "right of", "to the right of", "on the right of", "to the right side of", "on the right side of", "at the right of", "on right of", "to right of");
            Map(Tok.Rel, "InFront", "in front of", "in the front of", "before", "to the front of", "at the front of", "opposite", "opposite to", "across from", "facing the front of");
            Map(Tok.Rel, "Behind", "behind", "in back of", "at the back of", "to the back of", "in the back of", "at the rear of", "at the back side of", "right behind", "just behind");
            Map(Tok.Rel, "Near", "near", "near to", "next to", "beside", "besides", "close to", "closer to", "alongside", "adjacent to", "nearby", "from", "away from", "by the side of", "at the side of", "against", "over by", "right by", "right next to", "right beside", "just next to", "along", "at", "around by", "in the vicinity of", "along side", "up against", "close by", "adjacent", "bordering", "touching", "along the side of", "to the side of", "on the side of", "over near", "over next to", "over beside");
            Map(Tok.Rel, "Between", "between", "in between", "in the middle between");
            Map(Tok.Rel, "Above", "above", "over", "floating above", "hovering over", "hovering above");
            Map(Tok.Rel, "Center", "in the center", "in the middle", "in the centre", "to the center", "to the middle", "to the centre", "at the center", "at the centre", "at the middle",
                "in the middle of the room", "in the center of the room", "in the centre of the room", "in the center of the scene", "in the middle of the scene", "to the center of the room", "to the middle of the room", "at the center of the room", "center of the room", "middle of the room", "dead center", "in the middle of everything", "in the middle of the floor", "to the center of the scene", "to the middle of the scene");
            Map(Tok.Rel, "Floor", "on the floor", "on the ground", "to the floor", "onto the floor", "to the ground", "onto the ground", "down on the floor"); Map(Tok.Rel, "Corner", "in the corner", "in a corner", "into the corner", "to the corner", "in the corner of the room", "in a corner of the room", "in one corner", "in one of the corners", "to a corner", "into a corner", "in the corners", "in each corner", "in every corner", "in all corners", "in the four corners", "in all four corners", "at the corner", "in the far corner", "in the corner of the scene", "in a corner of the scene", "at the corners", "over in the corner");
            Map(Tok.Rel, "Wall", "against the wall", "along the wall", "by the wall", "to the wall", "against a wall", "near the wall", "next to the wall", "at the wall", "at the edge", "on the edge", "at the edge of the room", "to the edge", "along the edge", "along the walls", "against the walls", "at the edges", "to the edge of the room", "up against the wall", "along a wall", "on the edge of the room", "near the edge", "on the wall");
            Map(Tok.Around, "", "around", "surrounding", "all around", "round", "in a circle around", "in a ring around", "encircling", "right around", "all around the outside of");
            Map(Tok.Layout, "Row", "in a row", "in a line", "in line", "in one row", "into a row", "into a line", "side by side", "next to each other", "beside each other", "in a neat row", "in a straight line", "in a column", "lined up", "in single file", "in rows", "in a nice row", "in one line", "next to one another"); Map(Tok.Layout, "Stack", "on top of each other", "in a stack", "in a pile", "in a tower", "into a stack", "into a pile", "into a tower", "one on top of the other", "stacked", "on top of one another", "stacked up", "piled up", "stacked on top of each other", "one on top of another", "stacked on each other");
            Map(Tok.Layout, "Scatter", "scattered", "randomly", "all over", "at random", "in random places", "everywhere", "all over the place", "scattered around", "around randomly", "all around the room", "around the room", "around the scene", "all over the room", "throughout the room", "throughout the scene", "randomly around the room", "in random spots", "here and there", "spread out", "apart", "all over the scene", "in random positions", "all over the floor", "across the room", "across the scene", "scattered around the room", "randomly around", "around the place", "throughout", "spread around");
            Map(Tok.Layout, "=Row", "row of", "line of", "queue of", "rows of"); Map(Tok.Layout, "=Circle", "circle of", "ring of"); Map(Tok.Layout, "=Grid", "grid of", "square of", "group of", "cluster of", "bunch of", "field of", "array of"); Map(Tok.Layout, "=Stack", "stack of", "pile of", "tower of", "heap of", "column of"); Map(Tok.Layout, "=Scatter", "scattering of");
            Map(Tok.Layout, "Circle", "in a circle", "in a ring", "into a circle", "in circle");
            Map(Tok.Layout, "Grid", "in a grid", "into a grid", "in a square", "in grid", "together", "in a group", "in a cluster", "closer together", "in a formation");

            Map(Tok.Dir, "left", "left", "to the left", "leftwards", "on the left", "on the left side", "to the left side", "leftward", "at the left", "leftmost", "left most", "furthest left", "further left", "farther left", "further to the left", "over to the left", "left hand", "to its left");
            Map(Tok.Dir, "right", "right", "to the right", "rightwards", "on the right", "on the right side", "to the right side", "rightward", "at the right", "rightmost", "right most", "furthest right", "further right", "farther right", "further to the right", "over to the right", "right hand", "to its right");
            Map(Tok.Dir, "front", "in the front", "in its front", "on the front", "out front", "front", "forward", "forwards", "to the front", "closer", "in front", "at the front", "toward me", "towards me", "closer to me", "frontmost", "front most", "further forward", "nearest");
            Map(Tok.Dir, "back", "out back", "in its back", "back", "backward", "backwards", "to the back", "away", "farther", "further", "further away", "at the back", "in the back", "further back", "backmost", "rearmost", "furthest back", "furthest", "farthest");
            Map(Tok.Dir, "up", "up", "upwards", "upward", "higher", "into the air", "in the air"); Map(Tok.Dir, "down", "down", "downwards", "downward", "lower");
            Map(Tok.Spin, "ccw", "counterclockwise", "counter clockwise", "anticlockwise", "anti clockwise");

            Map(Tok.Unit, "m", "m", "meter", "meters", "metre", "metres"); Map(Tok.Unit, "cm", "cm", "centimeter", "centimeters", "centimetre", "centimetres");
            Map(Tok.Unit, "deg", "degree", "degrees", "deg"); Map(Tok.Unit, "ft", "feet", "foot", "ft"); Map(Tok.Unit, "in", "inch", "inches"); Map(Tok.Unit, "step", "step", "steps", "paces", "pace", "tiles", "tile", "squares", "units", "unit"); Map(Tok.Unit, "%", "percent"); Map(Tok.Unit, "times", "times around"); Map(Tok.Unit, "x", "times", "x", "times as big", "times bigger", "times larger", "times the size", "times as large");

            Map(Tok.Conj, "", "and", "then", "and then", "after that", "|", "plus", "and also", "as well as", "followed by"); Map(Tok.With, "", "with", "that has", "which has", "having", "featuring", "containing", "and with", "together with", "along with", "complete with", "including", "plus");
            Map(Tok.To, "", "to", "into", "so it is", "to be"); Map(Tok.By, "", "by");
            Map(Tok.Not, "", "don't", "do not", "dont", "never", "not", "without");
            Map(Tok.Det, "a", "a", "an", "another", "one more", "a new", "some kind of", "any", "more", "a single", "other", "of the", "a set of", "some new", "additional", "a few more", "yet another", "an extra", "extra", "a nice"); Map(Tok.Det, "other", "the other", "the others", "the remaining", "the rest of the"); Map(Tok.Det, "the", "the", "my", "this", "that", "its", "existing", "our", "your", "said", "that same", "the same", "the whole", "that there", "the entire");
            Map(Tok.All, "2", "every other", "every second", "each second", "alternate", "every alternate", "alternating"); Map(Tok.All, "", "all", "every", "each", "all of the", "all the", "all of", "both", "both of the");
            Map(Tok.Pron, "it", "it", "this one", "that one", "itself", "that thing", "this thing", "the thing", "him", "her"); Map(Tok.Pron, "them", "them", "those", "these", "they", "all of them", "both of them", "each of them", "all of those", "all of these", "themselves", "those ones", "these ones");
            Map(Tok.Pron, "all", "everything", "all objects", "all the objects", "every object", "the whole scene", "every single thing", "every thing", "all of it", "all the things", "all things", "every single object", "all the stuff", "anything", "all the furniture", "the furniture", "every item", "all items", "all the items", "it all", "all of the objects", "all this", "all that stuff", "all this stuff");
            Map(Tok.Generic, "People and animals", "animal", "animals", "pets", "farm animals", "wild animals", "creatures"); Map(Tok.Generic, "Vehicles", "vehicles"); Map(Tok.Generic, "Furniture", "furniture", "pieces of furniture"); Map(Tok.Generic, "", "object", "thing", "item", "objects", "things", "items", "ones");
            Map(Tok.Ordinal, "1", "first", "1st"); Map(Tok.Ordinal, "2", "second", "2nd"); Map(Tok.Ordinal, "3", "third", "3rd"); Map(Tok.Ordinal, "4", "fourth", "4th"); Map(Tok.Ordinal, "-1", "last", "latest", "newest");

            Map(Tok.Size, "0.5", "tiny", "very small", "miniature", "teeny", "mini", "itty bitty", "micro"); Map(Tok.Size, "0.7", "small", "little", "short", "very short", "smallest", "low", "petite", "compact", "smallish");
            Map(Tok.Size, "1.4", "big", "large", "tall", "biggest", "largest", "wide", "tallest", "long", "oversized", "great", "grand", "hefty"); Map(Tok.Size, "1.8", "huge", "giant", "very big", "very large", "enormous", "gigantic", "massive", "colossal", "humongous", "really big", "super big", "mega", "towering", "very long", "really long", "super long", "extremely long", "so long", "very very long", "extra long", "really really long", "long long", "as long as possible");
            Map(Tok.Compare, "1.3", "bigger", "larger", "taller", "a bit bigger", "a little bigger", "slightly bigger", "too small", "not big enough", "too short", "wider", "longer", "a bit longer", "a little longer", "slightly longer", "not long enough", "too tiny", "way too small", "a bit small", "a little small", "a bit larger", "a little larger", "slightly larger", "upscaled", "bigger in size", "somewhat bigger", "not tall enough", "greater"); Map(Tok.Compare, "0.75", "smaller", "shorter", "a bit smaller", "a little smaller", "slightly smaller", "too big", "too large", "too tall", "way too big", "a bit big", "a bit too big", "a little too big", "tinier", "slimmer", "narrower", "less big", "somewhat smaller", "too huge", "a bit large", "not small enough");
            Map(Tok.Compare, "1.8", "much bigger", "much larger", "way bigger", "a lot bigger", "a lot larger", "much longer", "way longer", "a lot longer", "far longer", "even longer", "far bigger", "way larger", "really huge", "super huge", "extra large"); Map(Tok.Compare, "0.5", "much smaller", "way smaller", "half as big", "half as long", "half its length", "half the length", "much shorter", "way shorter", "half the size", "half its size", "half as large", "a lot smaller", "half size", "half of its size", "far smaller", "super small", "super tiny", "really small", "extra small"); Map(Tok.Compare, "0", "normal size", "its normal size", "original size", "its original size", "regular size", "normal sized", "default size", "back to normal", "normal", "the original size", "medium", "the normal size");
            Map(Tok.Size, "9", "as long as possible", "as long as it can be", "as long as you can", "as long as can be", "the longest possible", "infinitely long", "endlessly long", "endless", "infinite", "unlimited in length");
            Map(Tok.Compare, "2", "twice as long", "twice its length", "twice the length", "double the length", "double its length", "twice as big", "twice as large", "twice the size", "twice its size", "double the size", "double its size");
            Map(Tok.Compare, "3", "three times as long", "three times longer", "three times as big", "triple the size");

            string[] units = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen", "twenty" };
            for (int i = 0; i < units.Length; i++) Map(Tok.Num, i.ToString(), units[i]);
            Map(Tok.Num, "90", "a quarter turn", "quarter turn", "a quarter of a turn"); Map(Tok.Num, "180", "a half turn", "half turn", "half a turn", "halfway around", "half way around", "a hundred and eighty"); Map(Tok.Num, "360", "a full turn", "full circle", "a full circle", "all the way around");
            string[] tens = { "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety" };
            for (int i = 0; i < tens.Length; i++) { Map(Tok.Num, ((i + 2) * 10).ToString(), tens[i]); for (int j = 1; j < 10; j++) Map(Tok.Num, ((i + 2) * 10 + j).ToString(), tens[i] + " " + units[j], tens[i] + units[j]); }
            Map(Tok.Num, "100", "hundred", "one hundred", "a hundred"); Map(Tok.Num, "180", "one hundred eighty", "one hundred and eighty", "one eighty");
            Map(Tok.Num, "0.5", "half", "half a"); Map(Tok.Num, "1.5", "one and a half");
            Map(Tok.Num, "2", "a couple of", "a couple", "a pair of", "couple of", "couple", "pair of", "a couple more", "a couple more of", "another couple of", "another pair of", "twin"); Map(Tok.Num, "3", "some", "a few", "few", "some more", "a handful of", "a trio of", "trio of"); Map(Tok.Num, "5", "several", "a bunch of", "multiple", "a group of", "a number of", "various", "a cluster of"); Map(Tok.Num, "8", "lots of", "many", "loads of", "a lot of", "tons of", "plenty of", "a load of", "a ton of", "a whole bunch of", "a crowd of", "so many", "numerous"); Map(Tok.Num, "12", "a dozen", "dozen"); Map(Tok.Num, "24", "two dozen"); Map(Tok.Num, "6", "half a dozen", "a half dozen"); Map(Tok.Num, "4", "a quartet of");
            Combining();
            foreach (var key in Phrases.Where(p => p.Value.Kind == Tok.Num).Select(p => p.Key).ToList())
            { var t = Phrases[key]; t.Number = float.Parse(t.Value, CultureInfo.InvariantCulture); Phrases[key] = t; }
            foreach (var c in Catalog.Colors.Keys) { Map(Tok.Color, c, c); if (c.Contains("gray")) Map(Tok.Color, c, c.Replace("gray", "grey")); }
            Map(Tok.Color, "purple", "violet", "lavender", "lilac", "plum", "indigo"); Map(Tok.Color, "gold", "golden", "bronze", "brass"); Map(Tok.Color, "pink", "magenta", "fuchsia", "rose", "salmon", "hot pink"); Map(Tok.Color, "dark blue", "navy", "navy blue", "midnight blue"); Map(Tok.Color, "light blue", "sky blue", "baby blue", "pale blue");
            Map(Tok.Color, "turquoise", "teal", "aqua", "aquamarine"); Map(Tok.Color, "dark red", "maroon", "burgundy", "crimson", "scarlet"); Map(Tok.Color, "light green", "lime", "mint", "lime green", "pale green"); Map(Tok.Color, "dark green", "olive", "forest green", "emerald"); Map(Tok.Color, "light gray", "silver"); Map(Tok.Color, "dark gray", "charcoal"); Map(Tok.Color, "beige", "cream", "tan", "ivory", "khaki", "sand"); Map(Tok.Color, "brown", "wooden", "chocolate", "wood"); Map(Tok.Color, "orange", "amber", "tangerine"); Map(Tok.Color, "yellow", "lemon"); Map(Tok.Color, "blue", "royal blue");
            Map(Tok.Color, "-", "darker", "a darker color", "a darker shade"); Map(Tok.Color, "+", "lighter", "paler", "a lighter color", "a lighter shade");
            Map(Tok.Color, "*", "random colors", "random colours", "different colors", "different colours", "colorful", "colourful", "a random color", "a random colour", "rainbow", "multicolored", "multicoloured", "random colored", "random coloured", "various colors", "rainbow colored", "all different colors", "in different colors", "in random colors", "a different color", "a different colour", "another color", "another colour");
            foreach (var r in Recipes.Names) { Map(Tok.Scene, r.Value, r.Key); }
            foreach (var t in Catalog.Types.Values)
                foreach (var name in t.Synonyms.Concat(new[] { t.Id }))
                {
                    Map(Tok.Noun, t.Id, name);
                    var plural = Pluralize(name); if (plural != name) singular[plural] = name;
                    Phrases[plural] = new Token { Kind = Tok.Noun, Text = plural, Value = t.Id, Plural = true };
                }
            foreach (var many in new[] { ("shelves", "shelf"), ("bookshelves", "shelf"), ("men", "person"), ("women", "person"), ("children", "person"), ("people", "person"), ("policemen", "person"), ("geese", "duck"), ("oxen", "cow"), ("cattle", "cow"), ("palms", "palm tree"), ("couches", "sofa"), ("goats", "sheep"), ("tracks", "railway") })
                Phrases[many.Item1] = new Token { Kind = Tok.Noun, Text = many.Item1, Value = many.Item2, Plural = many.Item1 != "tracks" };
            foreach (var road in new[] { "road", "street", "highway", "avenue" }) foreach (var which in new[] { "main", "side" })
                { Map(Tok.Noun, "street", which + " " + road); Phrases[which + " " + road + "s"] = new Token { Kind = Tok.Noun, Text = which + " " + road + "s", Value = "street", Plural = true }; }
        }

        public static string Pluralize(string w)
        {
            if (w.EndsWith("y") && w.Length > 2 && "aeiou".IndexOf(w[w.Length - 2]) < 0) return w.Substring(0, w.Length - 1) + "ies";
            if (w == "sheep" || w == "hay" || w == "stairs") return w;
            if (w.EndsWith("s") || w.EndsWith("x") || w.EndsWith("ch") || w.EndsWith("sh")) return w + "es";
            return w + "s";
        }

        public static List<Token> Tokenize(string text, List<string> notes)
        {
            text = System.Text.RegularExpressions.Regex.Replace(TrimChat(text), @"\bfloor (lamps?)\b", "standing $1", System.Text.RegularExpressions.RegexOptions.IgnoreCase); if (text.StartsWith("go to ", StringComparison.OrdinalIgnoreCase)) text = "take me to " + text.Substring(6);
            var words = Split(text);
            var tokens = new List<Token>();
            for (int i = 0; i < words.Count;)
            {
                bool matched = false;
                for (int len = Math.Min(longest, words.Count - i); len > 0 && !matched; len--)
                {
                    var phrase = len == 1 ? words[i] : string.Join(" ", words.GetRange(i, len));
                    if (Phrases.TryGetValue(phrase, out var t) && !(phrase == "well" && (i == 0 || words[i - 1] == "|"))) { tokens.Add(t); i += len; matched = true; }
                    else if (Fillers.Contains(phrase)) { i += len; matched = true; }
                }
                if (matched) continue;
                var w = words[i++];
                if (float.TryParse(w, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) { tokens.Add(new Token { Kind = Tok.Num, Text = w, Value = w, Number = n }); continue; }
                var fix = Correct(w);
                if (fix != null)
                {
                    notes.Add($"Read \"{w}\" as \"{fix}\".");
                    tokens.Add(Phrases[fix]);
                }
                else tokens.Add(new Token { Kind = Tok.Word, Text = w, Value = w });
            }
            return Tidy(tokens);
        }

        static bool AfterA(List<Token> l, int i)
        {
            while (--i >= 0) if (l[i].Kind == Tok.Det) return l[i].Value == "a"; else if (l[i].Kind != Tok.Color && l[i].Kind != Tok.Size) return false;
            return false;
        }

        static int StandsUp(List<Token> l, int i)
        {
            for (int j = i + 1; j < l.Count; j++)
                if (l[j].Kind == Tok.Dir && l[j].Value == "up") return j > i + 1 ? j : 0;
                else if (l[j].Kind != Tok.Pron && l[j].Kind != Tok.Det && l[j].Kind != Tok.Noun && l[j].Kind != Tok.Color && l[j].Kind != Tok.Size && l[j].Kind != Tok.Num && l[j].Kind != Tok.Ordinal && l[j].Kind != Tok.All) return 0;
            return 0;
        }

        /// <summary>Settles units and vague amounts: "2 feet", "a meter", "a bit to the left".</summary>
        static List<Token> Tidy(List<Token> l)
        {
            Func<float, Token> num = v => new Token { Kind = Tok.Num, Text = v.ToString(CultureInfo.InvariantCulture), Value = v.ToString(CultureInfo.InvariantCulture), Number = v };
            var metre = new Token { Kind = Tok.Unit, Text = "meters", Value = "m" };
            for (int i = 0; i < l.Count; i++)
            {
                var next = i + 1 < l.Count ? l[i + 1] : new Token { Kind = Tok.End, Text = "" }; var prev = i > 0 ? l[i - 1] : new Token { Kind = Tok.End, Text = "" };
                if (l[i].Kind == Tok.Bit)
                {
                    Func<Token, bool> side = t => t.Kind == Tok.Dir && t.Value != "up" && t.Value != "down" && t.Text != "closer";
                    if (side(next) || side(prev)) { float v = float.Parse(l[i].Value, CultureInfo.InvariantCulture); l[i] = num(v); l.Insert(i + 1, metre); i++; }
                    else { l.RemoveAt(i); i--; }
                }
                else if (l[i].Kind == Tok.To && l[i].Text == "over to" && next.Kind == Tok.Verb) { l[i] = Phrases["over"]; l.Insert(i + 1, Phrases["to"]); i++; }
                else if (l[i].Kind == Tok.Layout && l[i].Text == "scattered around" && (next.Kind == Tok.Det || next.Kind == Tok.Noun || next.Kind == Tok.Pron)) { l[i] = Phrases["scattered"]; l.Insert(i + 1, Phrases["around"]); i++; }
                // "benches all around the playground"
                else if (l[i].Kind == Tok.Layout && l[i].Text == "all around" && (next.Kind == Tok.Det || next.Kind == Tok.Noun || next.Kind == Tok.Pron)) l[i] = Phrases["around"];
                // "remove everything except the house"
                else if (l[i].Kind == Tok.Verb && l[i].Value == "clear" && next.Kind == Tok.Except) { l[i] = Phrases["delete"]; l.Insert(i + 1, Phrases["everything"]); }
                // "stairs" is one flight of stairs; "a sheep" is one sheep
                else if (l[i].Kind == Tok.Noun && l[i].Plural && (l[i].Text == "stairs" || l[i].Text == l[i].Value && AfterA(l, i))) { var one = l[i]; one.Plural = false; l[i] = one; }
                // "walk", "switch to first person view", "put me next to the car"
                else if (i == 0 && l[i].Kind == Tok.Verb && (l[i].Text == "walk" && next.Kind == Tok.End || l[i].Text == "put me" && next.Kind == Tok.Rel)) l[i] = Phrases["walk around"];
                else if (l[i].Kind == Tok.Verb && (l[i].Value == "swap" || l[i].Value == "move" || l[i].Value == "stopwalk") && next.Kind == Tok.To && i + 2 < l.Count && l[i + 2].Kind == Tok.Verb && l[i + 2].Value.EndsWith("walk")) { l.RemoveRange(i, 2); i--; }
                // "stand it up", "stand the lamp up again"
                else if (l[i].Kind == Tok.Verb && l[i].Text == "stand" && StandsUp(l, i) is int up && up > 0) { l[i] = Phrases["stand up"]; l.RemoveAt(up); }
                else if (l[i].Kind == Tok.Verb && l[i].Text == "again" && prev.Kind != Tok.End && prev.Kind != Tok.Conj) { l.RemoveAt(i); i--; }
                // "knock it over to make it rest on its side"
                else if (l[i].Kind == Tok.To && l[i].Text == "to" && next.Kind == Tok.Verb && next.Text == "make" && i > 0 && i + 2 < l.Count && l[i + 2].Kind == Tok.Pron) l[i] = Phrases["and"];
                else if (l[i].Kind == Tok.Verb && next.Kind == Tok.Pose && (l[i].Text == "rest" || l[i].Text == "sit" || l[i].Text == "stand" || l[i].Text == "lay") && prev.Kind == Tok.Pron) { l.RemoveAt(i); i--; }
                // "add a house and fence it in": something to do, not another object
                else if (l[i].Kind == Tok.Noun && (l[i].Text == "fence" || l[i].Text == "wall") && next.Kind == Tok.Pron && (prev.Kind == Tok.Conj || prev.Kind == Tok.End)) l[i] = new Token { Kind = Tok.Verb, Text = l[i].Text, Value = "fence" };
                else if (l[i].Kind == Tok.Conj && prev.Kind == Tok.Conj) { l.RemoveAt(i); i--; }
                // "the sofa colour": the word adds nothing after an object or a colour
                else if (l[i].Kind == Tok.Verb && (l[i].Text == "color" || l[i].Text == "colour" || l[i].Text == "shade") && (prev.Kind == Tok.Noun || prev.Kind == Tok.Color || prev.Kind == Tok.Generic || prev.Kind == Tok.Pron)) { l.RemoveAt(i); i--; }
                else if (l[i].Kind == Tok.Unit && l[i].Value != "times")
                {
                    float f = l[i].Value == "ft" ? 0.3048f : l[i].Value == "in" ? 0.0254f : l[i].Value == "step" ? 1 : 0;
                    if (prev.Kind == Tok.Det && prev.Value == "a") { l[i - 1] = num(1); prev = l[i - 1]; }
                    if (f > 0) { if (prev.Kind == Tok.Num) l[i - 1] = num(prev.Number * f); l[i] = metre; }
                }
                else if (l[i].Kind == Tok.Size && l[i].Text == "little" && prev.Kind == Tok.Det && i > 1 && l[i - 2].Kind == Tok.Dir) { l[i - 1] = num(0.5f); l[i] = metre; }
                // "a little to the left" is a distance, "a little table" a size.
                else if (l[i].Kind == Tok.Size && l[i].Text == "little" && prev.Kind == Tok.Det && next.Kind == Tok.Dir) { l[i - 1] = num(0.5f); l[i] = metre; }
            }
            return l;
        }

        /// <summary>The words and phrases with one meaning, simplest first, for the guide.</summary>
        public static IEnumerable<string> WordsFor(Tok kind, string value) => Phrases.Where(p => p.Value.Kind == kind && p.Value.Value == value && p.Key.All(c => char.IsLetter(c) || c == ' ') && !p.Key.Contains("dont")).Select(p => p.Key).OrderBy(k => k.Count(c => c == ' '));

        /// <summary>Every word the parser knows, for the offline speech grammar.</summary>
        public static IEnumerable<string> Vocabulary() => Phrases.Keys.Concat(Fillers).SelectMany(p => p.Split(' ')).Where(w => w.All(c => char.IsLetter(c) || c == '\'')).Distinct();

        /// <summary>Names the speech recogniser should expect in particular places of a sentence, as "kind[tab]phrase" lines.</summary>
        public static IEnumerable<string> SpeechNames()
        {
            foreach (var p in Phrases)
            {
                if (!p.Key.All(c => char.IsLetter(c) || c == ' ')) continue;
                if (p.Value.Kind == Tok.Noun) yield return (p.Value.Plural ? "nouns\t" : "noun\t") + p.Key + (p.Key == p.Value.Value || p.Value.Plural && p.Key == Pluralize(p.Value.Value) ? "\t5" : "");
                else if (p.Value.Kind == Tok.Color && p.Value.Value.Length > 1) yield return "color\t" + p.Key + (p.Key == p.Value.Value ? "\t3" : "");
                else if (p.Value.Kind == Tok.Size) yield return "size\t" + p.Key;
                else if (p.Value.Kind == Tok.Scene) yield return "scene\t" + p.Key;
            }
        }

        static List<string> Split(string text)
        {
            var sb = new StringBuilder();
            text = text.ToLowerInvariant().Replace('\u2019', '\'');
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool digitAfter = i + 1 < text.Length && char.IsDigit(text[i + 1]);
                bool digitBefore = i > 0 && char.IsDigit(text[i - 1]);
                if (c == '.' && digitAfter) { sb.Append(c); continue; }
                if (c == '-' && digitAfter && !(i > 0 && char.IsLetterOrDigit(text[i - 1]))) { sb.Append(c); continue; }
                if (c == ',' || c == ';' || c == '.' || c == '\n' || c == '!') sb.Append(" | ");
                else if (c == '%') sb.Append(" percent ");
                else if (c == '\u00B0') sb.Append(" degrees ");
                else if (char.IsLetter(c) && digitBefore && !IsOrdinalSuffix(text, i)) { sb.Append(' '); sb.Append(c); }
                else if (char.IsLetterOrDigit(c) || c == '\'') sb.Append(c);
                else sb.Append(' ');
            }
            return sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        }

        static bool IsOrdinalSuffix(string s, int i) => i + 1 < s.Length && (s.Substring(i, 2) == "st" || s.Substring(i, 2) == "nd" || s.Substring(i, 2) == "rd" || s.Substring(i, 2) == "th");

        /// <summary>Ordinary words that look like typos of ours but aren't.</summary>
        static readonly HashSet<string> Common = new HashSet<string>(("goat wolf fork knife coat form port tool cart part park lion bear deer fish cage sand wall night morning day evening noon weather tomorrow weekend visitors rows love like same take were them here good some sure than that this what when where which while with your from have hear live like list long look lots made make many most much must name near nice only open over play said seem show side time told tell true very want well went will word work year zoom also back been best both call came come cool dark does done down each even ever fast feel fine five food free full game gave girl give glad goes gone hard hate high hold home hope hour idea into just keep kind know last late left less life line heavy happy hungry joke music weather funny weird angry french france capital paris about above after today tonight thanks there these thing think those three trees under until using water world would write young " +
            "alone nook store story stuff sound sorry shine share sharp sweet smart smile sleep plaid striped sugar bread phone piano place places plane planes plate paper party print price dance dancing dream drink bland black dragon elephant spaceship unicorn horse mouse edge length width top busy cloud clock class clean clear close coast count cover crazy cross eating evening every early earth found front fresh fruit great green group guess heart hello hotel image issue large laugh light").Split(' '));

        /// <summary>The single closest vocabulary word, or null when nothing is close or two words tie.</summary>
        static string Correct(string w)
        {
            if (w.Length < 4 || Common.Contains(w) || Kin.Known(w)) return null;
            int max = w.Length >= 7 ? 2 : 1, best = max + 1; var hits = new HashSet<string>(); string word = null;
            foreach (var p in Phrases)
            {
                var k = p.Value.Kind;
                if (p.Key[0] != w[0] && Math.Min(p.Key.Length, w.Length) < 6) continue; // people rarely miss the first letter of a short word
                if (p.Key.Length < 4 || p.Key.Contains(" ") || !(k == Tok.Noun || k == Tok.Color || k == Tok.Verb || k == Tok.Rel || k == Tok.Compare || k == Tok.Dir && p.Key.Length > 6)) continue;
                int d = Distance(w, p.Key, best);
                if (d > max || d > best) continue;
                if (d < best) { best = d; hits.Clear(); }
                hits.Add(k + p.Value.Value); word = p.Key;
            }
            return hits.Count == 1 ? word : null;
        }

        /// <summary>Nearest known object names, for "did you mean" messages.</summary>
        public static string Suggest(string w)
        {
            var near = Catalog.Types.Keys.Where(k => Distance(w, k, 3) <= Math.Min(3, Math.Max(1, Math.Min(k.Length, w.Length) / 3))).OrderBy(k => Distance(w, k, 9)).Take(2).ToList();
            return near.Count == 0 ? null : string.Join(" or ", near);
        }

        /// <summary>Edit distance counting a swap of neighbours as one edit.</summary>
        static int Distance(string a, string b, int cap)
        {
            if (Math.Abs(a.Length - b.Length) > cap) return cap + 1;
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++) for (int j = 1; j <= b.Length; j++)
            {
                int c = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + c);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
            return d[a.Length, b.Length];
        }
    }
}
