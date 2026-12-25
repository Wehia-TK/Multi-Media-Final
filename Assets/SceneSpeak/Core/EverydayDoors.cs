using System.Linq;
using System.Text.RegularExpressions;

namespace SceneSpeak.Core
{
    /// <summary>Doors, fronts and facing, walkways for buildings and "organize the city", in the many ways people put them.</summary>
    public static partial class Everyday
    {
        const string Home = @"(?:house|home|cabin|cottage|building|tower|skyscraper|castle|barn|shop|store|school|church|mosque|hospital|villa|hut|hotel|museum|kiosk|lighthouse|gas station|apartment)";
        const string Way = @"(?:(?:front|main) )?(?:door(?:way)?s?|entrances?|entrys?|entries)";
        const string Faces = @"(?:fac(?:e|es|ing)|look(?:s|ing)? (?:(?:straight|directly|right|out) )?(?:at|towards?|onto)|point(?:s|ing)? (?:(?:straight|directly|right) )?(?:at|to|towards?)|open(?:s|ing)? (?:onto|to|towards?))";
        const string Any = @"(?:the|each|every|all(?: of)?(?: the)?|my|that|this|both(?: the)?|these|those)";
        const string Trails = @"(?:walk ?ways?|paths?|path ?ways?|foot ?paths?|side ?walks?|drive ?ways?|walking paths?)";
        const string Roads = @"(?:road|street|main road|main street|highway|avenue)s?";
        const string Start = @"(?:^\W*|(?<=[,;.]\s*)|(?<=\b(?:and|then|also)\s+))(?:(?:please|then|also|now|just|can you|could you|can we|i want you to|i want to|i need you to|let'?s|you should|try to|maybe) )*";
        const string End = @"(?=\s*(?:$|[,;.!?]|(?:and|then|so|while|with|but)\b))";

        /// <summary>Rules about a door only make sense for a building's own door, so they are skipped when a separate door stands in the scene.</summary>
        public static string Doors(string text, bool separate)
        {
            if (string.IsNullOrWhiteSpace(text)) return text;
            text = Regex.Replace(text, "[\"\u201c\u201d]", ""); text = Ways.Replace(text, m => string.Join("; ", Regex.Matches(m.Groups["l"].Value, @"\w+ \d+").Cast<Match>().Select(h => "add a walkway to " + h.Value)));
            foreach (var (from, to) in Order) text = from.Replace(text, to);
            if (!Regex.IsMatch(text, @"\b(?:door|doors|doorway|doorways|entrance|entrances|entry|front|fronts)\b", How)) return text;
            if (separate || Regex.IsMatch(text, @"\b(?:add|put|place|build|create|spawn|want|need) (?:a|an|another|one|two|three|\d+)(?: \w+)? (?:door|doorway)s?\b", How)) return text;
            // Where something goes: "on each side of the door of the house", "next to the building's entrance"
            text = Beside.Replace(text, m => (m.Groups["both"].Success ? "doorsides of " : m.Groups["side"].Success ? "door" + m.Groups["side"].Value.ToLowerInvariant() + " of " : "doorside of ") + Whose(m));
            text = Before.Replace(text, m => "in front of " + Whose(m));
            text = Toward.Replace(text, m => m.Groups["to"].Value + " " + Whose(m));
            // What a door faces, its building faces.
            foreach (var (from, to) in Turning) text = from.Replace(text, to);
            text = Subject.Replace(text, Owner);
            return text;
        }

        /// <summary>The building a door belongs to; "the door" on its own is that of the building being talked about.</summary>
        static string Whose(Match m)
        {
            if (m.Groups["y"].Success) return m.Groups["y"].Value; if (m.Groups["z"].Success) return m.Groups["z"].Value;
            var det = m.Groups["det"].Value.ToLowerInvariant(); bool many = m.Groups["door"].Value.EndsWith("s");
            return det == "its" ? "it" : det == "their" ? "them" : det.StartsWith("each") || det.StartsWith("every") ? "each doorfront" : many ? "the doorfronts" : "the doorfront";
        }

        /// <summary>"all the building doors face ..." is about all the buildings.</summary>
        static string Owner(Match m)
        {
            if (m.Groups["z"].Success)
            {
                var det = m.Groups["zd"].Value; var home = m.Groups["home"].Value; bool each = Regex.IsMatch(det, "each|every", How), many = m.Groups["door"].Value.EndsWith("s") || m.Groups["own"].Value.StartsWith("s");
                return det + home + (m.Groups["n"].Success ? m.Groups["n"].Value : each || !many ? "" : home.EndsWith("ch") ? "es" : "s");
            }
            return Whose(m);
        }

        // "the door of the house" | "house 2's door", "the building doors" | "the door", "its door"
        const string Doorway = @"(?:(?<det>" + Any + @"|its|their) (?<door>" + Way + @")(?: (?:of|to|on|at) (?<y>" + Any + @" (?:\w+ )??" + Home + @"(?:e?s)?(?: \d+)?|" + Home + @" \d+|it|them))?|(?<z>(?<zd>(?:" + Any + @" )?(?:(?!" + Home + @"\b)\w+ )?)(?<home>" + Home + @")(?<n> \d+)?)(?<own>'s|s'|s)? (?<door>" + Way + @"))\b";
        static readonly Regex Beside = new Regex(@"\b(?:(?<both>on (?:each|either|both|the two) sides? of|on both the sides of|flanking|framing|(?:next to|beside|by|near|at)(?= [^,;]*? on (?:both|each|either)(?: the)? sides?\b))|to the (?<side>left|right) of|next to|beside|alongside|near) " + Doorway + @"(?: on (?:both|each|either)(?: the)? sides?\b)?", How);
        static readonly Regex Before = new Regex(@"\b(?:(?:right |directly |just )?(?:at(?: the front of)?|in front of|before|outside(?: of)?|by)) " + Doorway, How);
        static readonly Regex Toward = new Regex(@"\b(?<to>up to|to|from|reaching|leading to|into) " + Doorway + @"(?!\s+(?:should|to|" + Faces + "))", How);
        static readonly Regex Subject = new Regex(@"\b" + Doorway + @"(?= (?:all |both )?(?:should |must |needs? to |has to |have to |to |is |are |be |will |would |can )*(?:all )?" + Faces + @"\b)", How);

        static readonly (Regex from, string to)[] Turning =
        {
            // "with its door facing the road", "so that the doors face the street"
            R(@",? (?:with|having) (?:all )?(?:their|its|the|his|her|every) (?:" + Home + @"(?:'s|s'|s)? )?" + Way + @" (?:all )?(?:is |are |to )?" + Faces + @"\b(?= away)?", " facing"),
            R(Start + @"(?:make sure|ensure|see to it)(?: that)? (?=(?:" + Any + @"|their|its) .*?\b" + Faces + @"\b)", "make "),
            R(@"\b(?:turn|rotate|spin|flip|orient|position|place|put|set|arrange|move|angle|adjust|have|get|swivel|make) (?<x>(?:" + Any + @" )(?:\w+ ){0,2}?\w+(?: \d+)?|" + Home + @" \d+|them|it|everything|" + Home + @"s)(?: around| round)?,? (?:so|such|until|till)(?: that)? (?:(?:its|their|the|all the|all their|every|all) )?(?:" + Home + @"(?:'s|s'|s)? )?(?:" + Way + @"|fronts?|front sides?) (?:all )?(?:(?:is|are|will be|should be|will|should|would) )?" + Faces + @"\b", "make ${x} face"),
            R(@",? (?:so|such|until|till)(?: that)? (?:(?:its|their|the|all the|all their|every|all) )?(?:" + Home + @"(?:'s|s'|s)? )?(?:" + Way + @"|fronts?) (?:all )?(?:(?:is|are|will be|should be|will|should|would) )?" + Faces + @"\b", " facing"),
            // "so the door is on the other side"
            R(@"\b(?:turn|rotate|spin|flip|swivel|move) (?<x>(?:" + Any + @" )(?:\w+ ){0,2}?\w+(?: \d+)?|" + Home + @" \d+|them|it)(?: around| round)?,? (?:so|such|until)(?: that)? (?:its|their|the) (?:" + Way + @"|fronts?) (?:is|are) (?:on|at|to) (?:the )?(?:other|opposite|back|wrong|far) ?(?:side|end)?\b", "turn ${x} around"),
            R(@"\b(?:turn|rotate|spin|flip|swivel) (?<x>(?:" + Any + @" )(?:\w+ ){0,2}?\w+(?: \d+)?|" + Home + @" \d+|them|it)(?: around| round)?,? (?:so|such|until)(?: that)? (?:its|their|the) (?:" + Way + @"|fronts?) (?:is|are) (?:on|at|to) (?:the )?(?<d>left|right|front)(?: side)?\b", "make ${x} face ${d}"),
            // "make their doors face the street"
            R(@"\b(?:make|have|let|get|turn|rotate|point) (?:all )?(?:of )?their (?:" + Way + @"|fronts?) (?:all )?(?:to )?" + Faces + @"\b", "make them face"), R(@"\b(?:make|have|let|get|turn|rotate|point) its (?:" + Way + @"|front) (?:to )?" + Faces + @"\b", "make it face"),
            R(Start + @"their (?:" + Way + @"|fronts?) (?:should|must|need to|have to) (?:all )?" + Faces + @"\b", "make them face"), R(Start + @"its (?:" + Way + @"|front) (?:should|must|needs to|has to) " + Faces + @"\b", "make it face"),
            R(@"\b(?:turn|rotate|point) (?<x>(?:all )?(?:the|every|each) (?:" + Home + @"(?:'s|s'|s)? )?" + Way + @") (?=(?:to|towards?) )", "make ${x} face "), R(@"(?<=\bface )(?:to|towards?) ", ""),
            // "the front of the car should face right"
            R(@"(?<!\b(?:in|at|to|near|by) )\bthe (?:front|fronts|front sides?|front end) of (?<y>(?:(?:" + Any + @") )?\w+(?: \w+)??(?: \d+)?)(?= (?:should |must |needs? to |has to |have to |to |is |are |be )*" + Faces + @"\b)", "${y}"),
        };

        // "make a walkway from the street to house 1, house 2 and house 3"
        static readonly Regex Ways = new Regex(Start + @"(?:make|build|add|create|lay|put|draw|construct|i want|i need) (?:an? |some |the )?" + Trails + @" (?:(?:going|leading|running|that goes?|that leads?|which leads?|starting|connecting) )?(?:(?:from|at) the (?:road|street) )?(?:(?:and )?(?:going|leading|reaching|running) )?(?:up to |to |and )?(?<l>" + Home + @" \d+(?:(?:,| and|, and) " + Home + @" \d+)+)" + End, How);
        const string Those = @"(?:(?:the |my |that |this )?\w+ \d+(?:(?:,| and|, and) (?:the )?\w+ \d+)*|" + Any + @" (?:\w+ ){0,2}?\w+|them|it|everything)";

        static readonly (Regex from, string to)[] Order =
        {
            R(@"^\W*(?:(?:hey|hi|hello|yo|ok|okay|oh|alright|come on|listen|thanks|sorry)[,!]? )+(?:man|dude|bro|buddy|mate|pal|guys?|friend|boss|computer|editor|there|you)\b[,!:]* (?=\w)", ""),
            R(@"\b(?:pointing|looking|aiming) away\b", "facing away"), R(@"\b(?:points?|looks?|aims?) away\b", "face away"), R(@"\b(?:do not|don'?t|does not|doesn'?t|should not|shouldn'?t|not) (?:face|look at)(?= )", "face away from"),
            R(@"\bset the (?:orientation|direction|rotation) of (?=\w)", "turn "), R(@"\b(?:have|has|with) (?:(?:their|its|the) )?(?:" + Way + @"|fronts?) (?=" + Faces + @"\b)", "face|"), R(@"\bface\|" + Faces, "face"),
            // "point the doors of house 1 and house 2 away from the road", "face house 1's front door towards the road"
            R(Start + @"(?:point|turn|aim|face|align|orient|direct|angle|rotate) (?:the )?(?:" + Way + @"|fronts?) of (?<x>" + Those + @"|all (?:the |of the )?(?:" + Digit + @" )?" + Home + @"s) (?:(?<a>away from)|to|towards?|at|onto) (?!face|be |look|point|open)(?=\w)", "make ${x} face ${a} "),
            R(Start + @"(?:point|turn|aim|face|align|orient|direct|angle|rotate) (?<x>\w+ \d+|(?:the |my )" + Home + @")'s? (?:" + Way + @"|front) (?:(?<a>away from)|to|towards?|at|onto) (?!face|be |look|point|open)(?=\w)", "make ${x} face ${a} "),
            // In "the houses along the road with their doors facing it", "it" is the road.
            R(@"(\b" + Home + @"(?:s| \d+)\b[^;.]*?\bthe (?<r>road|street)\b[^;.]*?\bfac(?:e|es|ing)) it\b", "$1 the ${r}"),
            R(@"(?<=\b(?:bush|shrub|tree|flower|hedge|plant)(?:e?s)?) planted(?= (?:next|by|in|on|at|along|around|near|beside|behind|outside)\b)", ""), R(@"\bvegetation\b", "bush"),
            R(@"\b(?:exactly|precisely) (?=(?:in front of|at|before|behind|next to|along|beside)\b)", ""), R(@"\b(?:directly |straight |right )?ahead of\b", "in front of"),
            R(@" to (?:point|turn|aim) (?:their|the) (?:" + Way + @"|fronts?) (?:(?:straight|directly|right) )?(?:at|to|towards?) each other\b", " so that they face each other"),
            R(Start + @"(?:i|we) (?:need|want|would like|'d like) (?<x>" + Those + @") (?:positioned|placed|set|arranged|standing) (?=(?:so|such)\b)", "turn ${x} "),
            R(@"(?<=\bdegrees),? (?:so|to)(?: that)? (?:fix|(?:the|its|it)\b).*?\b(?:correct|right|proper|properly|correctly|better|orientation|alignment)\b.*$", ""),
            // "two bushes flanking the entrance" are two, not two on each side.
            R(@"\b(?:two|2|a pair of|a couple of|a pair) (?=(?:\w+ ){1,3}(?:flanking|framing|on (?:both|either)(?: the)? sides? of) (?:(?:the|its|their|each|every) )?(?:[\w']+ ){0,3}?(?:doors?|doorways?|entrances?|entry)\b)", "one "),
            // Compass points, as on a map: north is away from the viewer.
            R(@"\b(?:to the |just |directly )?north of\b", "behind"), R(@"\b(?:to the |just |directly )?south of\b", "in front of"), R(@"\b(?:to the |just |directly )?east of\b", "to the right of"), R(@"\b(?:to the |just |directly )?west of\b", "to the left of"),
            R(@"\b(fac(?:e|es|ing)) (?:directly |straight |right |squarely |fully )?(?:to|towards?|at|onto)(?= (?!the (?:left|right|front|back)\b)(?:the|this|that|each|its|my|it|them|him|her|" + Home + @")\b)", "$1"),
            R(@"\b(?:the )?" + Way + @" of (?<x>\w+ \d+(?:(?:,| and|, and) \w+ \d+)+) (?=" + Faces + @"\b)", "${x} "),
            R(Start + @"(?:have|let|get|i want|i need|i'd like) (?<x>" + Those + @") (?:to )?(?=(?:face outward|" + Faces + @")\b)", "make ${x} "),
            // "line the houses up straight along the road so the doors face it"
            R(Start + @"(?:line|align|arrange|place|put|orient|reorient|set|position|move) (?:up )?(?<x>\w+ \d+(?:(?:,| and|, and) \w+ \d+)+|(?:all )?(?:of )?(?:the |my |these |those )?(?:" + Digit + @" )?" + Home + @"s) (?:up )?(?:straight |exactly |perfectly |neatly |nicely |evenly |parallel |in a line |in a row )*(?:along|alongside|parallel to) the (?:road|street)(?: axis| line| edge)?(?:(?: so(?: that)?| with) .*?" + Faces + @" (?:it|the (?:road|street)))" + End, "put ${x} along the road; make them face the road"),
            R(Start + @"(?:make|turn|align|set|orient|put) (?<x>\w+ \d+(?:(?:,| and|, and) \w+ \d+)*|(?:all )?(?:the |my |these |those )" + Home + @"s?)(?<=" + Home + @"(?:s| \d+)?) (?:to be )?parallel (?:to|with) the (?:road|street)\b(?: so(?: that)? .*)?", "make ${x} face the road"),
            // "now put them back" is not "move them backwards"
            R(@"^\W*(?:(?:now|ok|okay|please|then|no|actually|wait)[, ]+)*(?:(?:put|turn|change|set|bring|move) (?:it|them|that|this|everything) back (?:again |please |to )?(?:how|the way|where|like|as|normal|what)\b.*|(?:put|turn|change|set) (?:it|them|that|this|everything) back(?: again| please| now)?)\W*$", "undo"),
            // "turn the school so i can see the door"
            R(Start + @"(?:turn|rotate|spin|swing|move|make|face) (?<x>" + Those + @")(?: around)? so (?:that )?(?:i|we) (?:can |could |will )?(?:see|look at) (?:its|the|their) (?:" + Way + @"|fronts?|faces?|front sides?)" + End, "make ${x} face me"),
            R(@"^\W*(?:i|we) (?:can'?t|cannot|can not|don'?t) see (?:the|its|their) (?:" + Way + @"|front) of (?<x>[\w ]+?)\W*$", "make ${x} face me"),
            R(Start + @"(?:make |put |turn )?(?:the|all the|all|their) (?:(?:" + Home + @")(?:'s|s'|s)? )?(?:" + Way + @"|fronts?) (?:should |must |need to |have to |to |all |be )*(?:on|at|towards?|to) the " + Roads + @"(?: side)?" + End, "make the doorfronts face the road"),
            // "park 3 cars along the road facing the same way"
            R(Start + @"(?<x>(?:add|park|put|place|create|give me|i want|line up) [^,;]*?),? (?:all )?(?:and )?(?:facing|pointing|looking|heading) (?:in )?the same (?:way|direction)" + End, "${x}; make them face alike"),
            // Questions about what faces what
            R(@"^\W*(?:which|what|how many) (?!way|direction|side)(?<x>\w+s) (?:are|is) (?:" + Faces + @"|facing).*$", "whichway the ${x}"), R(@"^\W*(?:is|are|does|do) (?<x>" + Those + @") (?:facing|face|pointing|point|looking|look)\b.*$", "whichway ${x}"),
            // Why it should be done isn't something to do.
            R(@"(?<=\b(?:turn|rotate|spin|flip|swing|make|move)\b.*?),? (?:since|because|cause) (?:its|their|the|it'?s|it|they|they'?re) .+$", ""), R(@"(?<=\b(?:turn|rotate|spin|move|swing)\b.*?) to (?:align|fix|correct|straighten|sort out) (?:the|its|their) (?:" + Way + @"|fronts?|direction|orientation)\b.*$", ""),
            R(@"\b(fac(?:e|es|ing)|point(?:s|ing)?|look(?:s|ing)?) out(?:side|wards?)?\b(?! (?:of|to|at|onto|over|towards?|on)\b)", "face outward"),
            R(@"\bfac(?:e|es|ing) (?:in )?the (?:opposite|other) (?:way|direction|side)(?: a?round)?\b", "face the other way"),
            R(@"(?<=\b(?:doors?|entrances?|fronts?|doorways?) )(?:(?:is|are|be) )?(?:oriented|aligned|pointed|turned|aimed|directed|angled) (?:(?:directly|straight) )?(?:to|towards?|at)\b", "face"),
            R(@"\b(?:two|2) times (?:bigger|larger|as (?:big|large))\b", "twice as big"),
            R(@",? (?:until|till|so|so that|such that) (?:the|their|both|both the|both their) " + Way + @" (?:meet|touch|line up|(?:are|stand) (?:directly |right )?opposite(?: each other| one another| to each other)?)\b", " so that they face each other"),
            R(@"(?<=\ba?round )(?:by )?(?:half a turn|a half[ -]turn)\b", "180 degrees"), R(@"\b(turn|rotate|spin|swing|flip) (?<x>" + Those + @") (?:exactly |by )?(?:half a turn|a half[ -]turn)\b", "$1 ${x} 180 degrees"),
            R(@" by " + Digit + @"(?:[ -]?\w+)? degrees?(?= so (?:that )?(?:its|their|the) (?:" + Way + @"|fronts?) )", ""),
            R(Start + @"(?:i|we) (?:need|want|would like|'d like) (?<x>" + Those + @") (?<v>turn|rotat|spun|mov|flipp|paint|delet|remov)(?:ed)? (?=\w)", "${v}|${x} "), R(@"\b(turn|mov|rotat|paint|delet|remov|flipp|spun)\|(?<x>" + Those + @") ", "$1| ${x} "),
            R(@"\bturn\| ", "turn "), R(@"\bspun\| ", "spin "), R(@"\bflipp\| ", "flip "), R(@"\bpaint\| ", "paint "), R(@"\b(mov|rotat|delet|remov)\| ", "$1e "),
            R(@"\b(?:turn|rotate|swing|spin|pivot|reorient|orient|adjust|align) (?<x>" + Those + @") to (?:make|have|let|get|make sure|ensure)(?: that)? (?:its|their|the) (?:" + Way + @"|fronts?) (?=" + Faces + @"\b)", "make ${x} "),
            R(@"\b(?:re-?orient|orient|align|adjust|angle|swing|pivot) (?<x>" + Those + @"(?:'s? " + Way + @")?) (?:to |so (?:that )?(?:it|they) )(?=" + Faces + @"\b)", "make ${x} "), R(@"\bre-?orient(?= )", "turn"),
            R(@"\b(?:have|get|let) (?:someone|somebody|a (?:person|man|woman)) (?:to )?(?:stand|wait|be|sit)(?:ing)?\b", "add a person"),
            R(@"\b(?:foliage|greenery|shrubbery)\b", "bush"), R(@"\bbeside (each|either) side of\b", "on $1 side of"), R(@"\b(?:at|to|along|by|near) (each|either|both) (sides?) of\b", "on $1 $2 of"),
            // "put houses 2 and 3 on one side and houses 1 and 4 on the other"
            R(@"\b(?:put|place|move|set|stack|arrange|position|line up) (?<a>" + Those + @") (?:on|along|to) (?:the )?(?:one|a|this|first) side(?: of (?:the )?" + Roads + @")?,? ?(?:and |but |with |while |then |; ?)*(?:(?:put|place|move|set|arrange|position|line up|putting|placing|moving|leaving) )?(?<b>" + Those + @") (?:on|along|to) (?:the )?(?:other|opposite|second|far)(?: side)?(?: of (?:the )?(?:" + Roads + @"|it))?" + End, "put ${a} behind the road; put ${b} in front of the road"),
            R(@"\b(?:driv(?:e|ing)|go(?:ing)?|head(?:ed|ing)?|fac(?:e|ing)|look(?:ing)?|point(?:ing)?) (?:in )?(?:all )?the same (?:direction|way)\b", "face alike"),
            R(@"\b(?:maybe|perhaps|possibly)(?: even| also)? (?=(?:some |a |an |the )?\w)", ""), R(@"(?<=\b(?:and|with|or) )even (?=\w)", ""),
            // Said twice: "face the road, like the door of the building faces the road"; "on both sides of the street, not in front of the road"
            R(@"(\b" + Faces + @" (?:the |each |their )?" + Roads + @"),? (?:like|i mean|meaning|as in|so|so that|such that|that is|basically|you know|with)(?: that)? (?:(?!\band\b)[\w']+ ){0,8}?" + Way + @"\b(?: (?!and\b)[\w']+){0,6}? " + Faces + @" (?:the |each |their )?" + Roads + @"\b", "$1"),
            R(@"(\b(?:on|along|beside|next to|behind|by|at) (?:(?!and\b)[\w']+ ){0,5}?" + Roads + @"),? (?:and |but |instead of |rather than )?(?:(?:are |should be |do |put them |place them )?not |never )?(?:standing |being |blocking |block )?(?:in front of|in the middle of|on top of|inside|in the way of|on|in) (?:the |a |any )?" + Roads + @"\b(?<=\b(?:not|never|instead of|rather than)\b.*)", "$1"),
            // "make the buildings walkways", "the houses need paths", "walkways for all the buildings"
            R(Start + @"(?:make|give|build|add|create|lay|put|get|provide|connect)(?: for)? (?:(?:all|each|every)(?: of)? )?(?:the )?(?<h>" + Home + @")(?:e?s)?(?: all)?(?: (?:to have|have|get|with|to|some|a|an|their|own|each|nice|little|proper))* " + Trails + @"(?: (?:each|too|as well|to the (?:road|street)|up to the (?:road|street)|to them|in front(?: of them)?|leading (?:up )?to (?:them|the (?:road|street))))*" + End, "add a walkway to every ${h}"),
            R(Start + @"(?:all |each |every )?(?:of )?(?:the )?(?<h>" + Home + @")(?:e?s)? (?:all )?(?:need|needs|should have|should all have|must have|want|could use|should get|have to have|are missing|is missing|don'?t have|doesn'?t have(?: any)?) (?:some |a |an |their own |its own |any )?" + Trails + @"(?: (?:each|too|as well|to the (?:road|street)|in front(?: of them)?))*" + End, "add a walkway to every ${h}"),
            R(Start + @"(?:make|build|add|create|lay|put|draw) (?:some |a few |the )?(?:walk ?ways|paths|path ?ways|foot ?paths|side ?walks|drive ?ways) (?:for|to|up to|leading (?:up )?to|in front of|at|from the (?:road|street) to) (?:(?:all|each|every|all of) )?(?:the )?(?<h>" + Home + @")(?:e?s)" + End, "add a walkway to every ${h}"),
            // "organize the city more"
            R(Start + @"(?:re)?(?:organi[sz]e|arrange|tidy(?: up)?|neaten(?: up)?|sort(?: out)?|straighten(?: up| out)?|fix(?: up)?|clean up|order|structure|lay out|align) (?:(?:the|this|my|our|all|all the|all of the) )?(?:(?:whole|entire|rest of the) )?(?:city|town|village|neighbou?rhood|suburb|layout|city layout|town layout|streets?|city block|map)(?:'s)?(?: layout| buildings)?(?: (?:more|better|a bit|a little|neatly|nicely|properly|again|please|up|correctly|well|now|in a (?:better|nicer|neater|more organi[sz]ed) way|so it (?:looks|is) (?:better|nicer|neater|good|neat|tidy|organi[sz]ed)))*" + End, "tidyup"),
            R(Start + @"(?:re)?(?:organi[sz]e|arrange|tidy up|tidy|neaten(?: up)?|sort(?: out)?|straighten(?: up| out)?|align|line up|lay out) (?:(?:the|these|those|my|our|all|all the|all of the) )?(?<h>" + Home + @")(?:e?s)(?: (?:more|better|a bit|a little|neatly|nicely|properly|again|please|up|correctly|well|now|along the (?:road|street)|on both sides of the (?:road|street)|in a (?:better|nicer|neater|more organi[sz]ed) way))*" + End, "tidyup the ${h}s"),
            R(Start + @"(?:re)?(?:organi[sz]e|neaten(?: up)?|sort out|straighten(?: up| out)?|tidy up) (?:everything|it all|it|them|all of it|the (?:whole )?(?:scene|room|place|world|layout)|all the objects|things|stuff|the objects)(?: (?:more|better|a bit|a little|neatly|nicely|properly|again|please|up|correctly|well|now))*" + End, "tidyup"),
            R(Start + @"(?:make|get) (?:the |this |my )?(?:city|town|village|neighbou?rhood|scene|street|layout|it|everything) (?:look |be |to be |to look )?(?:a bit |a lot |much |way )?(?:more |better )?(?:organi[sz]ed|neat|neater|tidy|tidier|orderly|structured|arranged|ordered|aligned)(?: better)?" + End, "tidyup"),
            R(Start + @"(?:the |this |my |all the |these )?(?:city|town|village|neighbou?rhood|layout|" + Home + @"(?:e?s)) (?:is|looks|are|look) (?:too |very |so |all |a bit |kind of |really )?(?:messy|a mess|disorgani[sz]ed|unorgani[sz]ed|chaotic|random|untidy|all over the place|cluttered)" + End, "tidyup"),
            // "the car should face right"
            R(Start + @"(?<x>" + Any + @" [\w' ]+?|" + Home + @" \d+) (?:should|must|needs? to|has to|have to|ought to) (?:all |both |be )*(?=" + Faces + @"\b)", "make ${x} "),
            // The wrong way round
            R(Start + @"(?:why (?:is|are) )(?<x>[^,;]+?) (?=(?:facing|turned|looking|pointing) (?:the wrong|backwards?))", "${x} is "),
            R(Start + @"(?:i think |it looks like |it seems |but )?(?<x>(?:" + Any + @" )?[\w' ]+?) (?:is|are|was|were|'s|'re) (?:all |both |still )?(?:(?:facing|turned|looking|pointing|standing|placed|put) )?(?:in |around )?(?:the wrong (?:way|direction)(?: a?round)?|the other way(?: a?round)?|backwards?|back to front)" + End, "make ${x} face properly"),
            R(@"\b" + Faces + @" (?:in )?the (?:right|correct|proper) (?:way|direction)" + End, "face properly"),
            // "turn the chairs away from the table", "i want every house to face the road", "face to the right"
            R(@"\b(?:turn|rotate|point|spin|aim|swivel|angle) (?<x>(?:(?:" + Any + @" )(?:\w+ ){0,2}?\w+(?: \d+)?|\w+ \d+|them|it|everything))(?: around| all)? (?:to (?:face|look|point) )?away from (?=\w)", "make ${x} face away from "),
            R(@"\b(?:turn|rotate|point|spin|swivel) (?<x>(?:(?:" + Any + @" )(?:\w+ ){0,2}?\w+(?: \d+)?|\w+ \d+|them|it|everything)) (?:back|around|back around) (?:to|towards?|to face|around to) (?=(?:the|this|that|my|each) )", "make ${x} face "),
            R(@"\b(?:back|right|all) (?=around" + End + ")", ""),
            R(@"\b(fac(?:e|es|ing)|look(?:s|ing)?|point(?:s|ing)?) (?:(?:to |towards? )(?:the )?|the )(?=(?:left|right|front|back)" + End + ")", "$1 "), R(@"\b(face|facing) the back" + End, "$1 back"),
            R(Start + @"(?:i (?:want|need|would like|'d like)|i'd like|have|let|get) (?<x>(?:" + Any + @" )[\w' ]+?) (?:to )?(?=" + Faces + @"\b)", "make ${x} "),
            R(@"\bwith (?:its|their|the) (?:" + Way + @"|fronts?) (?:to|towards?|on|at|onto) (?=(?:the|this|that|each) )", "facing "),
            R(@"\b(?:has|have|had) (?:its|their|the) (?:own )?(?:" + Way + @"|fronts?) (?:to|towards?|on|at|facing|onto) (?=(?:the|this|that|each|its|their) )", "should face "),
            R(Start + @"(?:make sure|ensure|see to it|be sure)(?: that)? (?<x>(?:" + Any + @" )[\w' ]+?) (?:should |must |will |are |is |all )*(?=" + Faces + @"\b)", "make ${x} "),
            // Conversation
            R(@"\b(?:talking|speaking|chatting|looking|staring|smiling|waving|having a (?:chat|conversation|talk)) (?:to|with|at) (?:each other|one another)\b", "facing each other"), R(@"\b(?:having a (?:chat|conversation|talk)|in (?:a )?conversation|talking together|chatting together)" + End, "facing each other"),
            R(@"^\W*turn (?<x>(?:the|this|that|my) \w+(?: \d+)?) back (?:to|towards?|around to) (?=(?:the|this|that|my) )", "make ${x} face "),
            // Questions
            R(@"^\W*(?:(?:can|could) you (?:tell me|say) )?(?:which|what) (?:way|direction|side) (?:is|are|does|do) (?<x>.+?) (?:facing|face|pointing|point|looking|look|turned)(?: at| to| towards?| in)?\W*$", "whichway ${x}"),
            R(@"^\W*(?:where|what|who|whom) (?:is|are|does|do) (?<x>.+?) (?:facing|face|looking at|look at|pointing at|point at|pointing|looking)\W*$", "whichway ${x}"),
            R(@"^\W*(?:where|which (?:side|way)|on which side) (?:is|are) (?:the |its |their )?(?:front )?(?:doors?|entrances?|fronts?) of (?<x>.+?)\W*$", "whichway ${x}"),
            R(@"^\W*(?:where|which (?:side|way)|on which side) (?:is|are) (?<x>(?:the |this |that )?" + Home + @"(?: \d+)?)(?:'s|s'|s)? " + Way + @"\W*$", "whichway ${x}"),
            R(@"\b(?:door ?mat|welcome mat)s?\b", "small rug"),
        };

        /// <summary>"where is the door", when that can only mean a building's own.</summary>
        static readonly Regex WhereDoor = new Regex(@"^\W*(?:where|which (?:side|way)) (?:is|are) (?<d>the|its|their|all the) (?:front |main )?(?<n>doors?|entrances?)\W*$", How);
        public static string Asked(string text, bool separate) => separate || text == null ? text : WhereDoor.Replace(text, m => "whichway " + (m.Groups["d"].Value.ToLowerInvariant() == "its" ? "it" : m.Groups["d"].Value.ToLowerInvariant() == "their" ? "them" : m.Groups["n"].Value.EndsWith("s") ? "the doorfronts" : "the doorfront"));
    }
}
