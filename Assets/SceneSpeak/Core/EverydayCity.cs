using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SceneSpeak.Core
{
    /// <summary>Large districts, roads and their width and length, in the words people use for them.</summary>
    public static partial class Everyday
    {
        const string Many = @"(?:\d+|a hundred|one hundred|two hundred|three hundred|five hundred|fifty|forty|thirty|twenty|sixty|seventy|eighty|ninety)";
        static readonly Dictionary<string, string> Tens = new Dictionary<string, string> { { "a hundred", "100" }, { "one hundred", "100" }, { "two hundred", "200" }, { "three hundred", "300" }, { "five hundred", "500" }, { "fifty", "50" }, { "forty", "40" }, { "thirty", "30" }, { "twenty", "20" }, { "sixty", "60" }, { "seventy", "70" }, { "eighty", "80" }, { "ninety", "90" } };
        static string Digits(string n) => Tens.TryGetValue(n.Trim().ToLowerInvariant(), out var d) ? d : n;
        const string Townlike = @"(?:city|town|village|neighbou?rhood|downtown|metropolis|suburb|district)";

        static readonly Regex Peopled = new Regex($@"\b(?<w>{Townlike})(?: scene)?(?: that (?:has|contains)| which has| with| of| containing| having| made (?:up )?of| consisting of)(?: about| around| at least| over| more than| like| maybe| exactly)? (?<n>{Many})(?: different| random| various| modern| big| large| tall)* (?<h>buildings|houses|homes|skyscrapers|towers|shops|apartments)\b", How);

        /// <summary>Applied before anything else: they find the borders between the parts of a long spoken sentence.</summary>
        static readonly (Regex, string)[] Breaths =
        {
            // One breath without an "and": "make it night also in the city make all the buildings have walkways make their road longer"
            R(@"(?<=\b(?:make|add|put|build|create|have|give|turn|move|place|remove|delete)\b[^,;.]*?\w)(?<!\b(?:and|then|to|please|you|i|we|me|us|can|could|or|just|now|also|lets|let's|like|would|will|should|that|want|need|help|of))(?: also)? make (?=(?:the|it|them|all|their|its|every|each|this|that|these|those|my|sure)\b)", " and make "),
            R(@"\bmake it (night|day|noon|morning|evening|sunset|sunrise|dark|foggy|rainy|snowy|sunny) also in the (?:city|town|scene|world|village|park) and\b", "make it $1 and"), R(@"\bmake their (road|street|highway)(s?)\b", "make the $1$2"),
            R(@"^(\W*)(?:i|we)(?: would| 'd|'d)? (?:like|want|need|love|wish)(?: you)?(?: to)? (?=(?:make|move|add|put|turn|delete|remove|build|change|have|place|rotate|widen)\b)", "$1"),
            R(@",? (?:and |then |also |but )*(?:move|shift|push|adjust|rearrange|relocate|fix|change|update|resize) (?:everything|anything|the rest|other things|whatever|all the things|all things|things|the others|the other things|the buildings|stuff)(?: else)?(?: around it| on it| near it)?(?: (?:that|which|who|what))?(?: (?:needs?|has|have|must|should|is|are))?(?: to)?(?: be)?(?: (?:moving|moved|move|adjusting|adjusted|changing|in the way|affected|necessary))*(?: (?:accordingly|as needed|if needed|if necessary|to fit|to make (?:room|space)|out of the way|as well|with it|along))+\s*[.!]?$", ""),
            R(@",? (?:and |then )*(?:move|shift|push) (?:everything|anything|whatever)(?: else)? (?:that |which )?(?:needs? (?:moving|to (?:be )?moved?)|is in the way|has to (?:be )?moved?)\s*[.!]?$", ""),
            R(@"\b(make (?:the |all the |every |my )(?:main )?(?:road|street|highway)s?) (?:to )?(?:look(?:s)?|seem|feel|be|go on) (?:like )?(?:a |an |the )?(?:unlimited|infinite|endless|never ending|neverending|limitless|forever)(?: \w+)?\b", "$1 as long as possible"),
            R(@"\b(?:as |just )?(?:like )?(?:make|making) (?:it|them) look(?:s)? like (?:a |an |the )?(?:unlimited|infinite|endless|never ending|neverending|limitless)(?: \w+)?(?: (?:infinite|endless|unlimited|forever))?\b", "as long as possible"),
            R(@"\b(?:very |really |so )*long,? (?:as |like |so )*as long as possible\b", "as long as possible"),
            R(@"^(\W*)take the (bus|car|truck|taxi|van|vehicle)(e?s)? and (?=make\b)", "$1make the $2$3 smaller and "),
        };

        static readonly (Regex, string)[] Wide =
        {
            R(@"\b(cars|vehicles|traffic)(?:,? and|,? or|,) (?:other )?(?:stuff|things|everything|so on|all that|whatever)(?: like that)?\b", "$1 and trees and people"),
            R(@"\b(?:make|have|let) (?:every|each|all(?: of)?(?: the)?|the) (building|house|shop|cottage|tree|car|bench|road|street)s? have (\d+|two|three|four|five|some|a|an) (?!floors?\b|stor(?:y|ies|eys?)\b|levels?\b|lanes?\b|bike|walkway|path|door|different|random|more\b|less\b|fewer\b)(\w+)\b", "put $2 $3 next to every $1"),
            R(@"^(\W*)(?:please )?(?:add|put|build|place|create|make|i want|i need|give me) ((?:a|an|the|two|three|some|\d+) .+?),? (?:up )?(?:on|onto|on top of|at the top of|atop) (?:top of )?an? (?:\w+ )?(?:hill|hilltop|plateau|mountain|mountaintop)( (?:to the (?:left|right) of|(?:left|right) of|next to|near|beside|behind|in front of) (?:the|a|an) [a-z ]+?\d*)(?=$|[.,;]| and | then )", "$1add a hill$3 and put $2 on the hill"),
            R(@"^(\W*)(?:please )?(?:add|put|build|place|create|make|i want|i need|give me) ((?:a|an|the|two|three|some|\d+) .+?),? (?:up )?(?:on|onto|on top of|at the top of|atop) (?:top of )?an? (?:\w+ )?(?:hill|hilltop|plateau|mountain|mountaintop)\b", "$1add a hill and put $2 on the hill"),
            R(@"\bso (?:that )?(?:they|it|the \w+) (?:all )?(?:can |could |will |would )?(?:all )?fit(?:s)?\b.*$", ""),
            // "walkways going up to the shop": there is no verb, so it is a wish to have them
            R(@"^(\W*)(?:some |the )?(walkways?|paths?|footpaths?|sidewalks?) (?:going|leading|running|that go|that lead)(?: up)? to (?:the |all the |every |each )?(shop|kiosk|house|building|coffee shop|cottage)s? and (?:the |all the )?(shop|kiosk|house|building|coffee shop|cottage)s?\b", "$1add walkways to all the $3s and add walkways to all the $4s"),
            R(@"\b(?:have|add|make|put|build|create) (walkways?|paths?|footpaths?|sidewalks?) (?:going |leading |running )?(?:up )?to (?:the |all the |every |each )?(shop|kiosk|house|building|coffee shop|cottage)s? and (?:the |all the )?(shop|kiosk|house|building|coffee shop|cottage)s?\b", "add walkways to all the $2s and add walkways to all the $3s"),
            // "the walkways are messed up, fix them"
            R(@"\b(?:the |my |all the |all )?((?:walkway|path|road|street|building|house|shop|kiosk|car|tree|streetlight|light|fence)s?) (?:is|are|look|looks|got|went|became) (?:now |all |a bit |totally |completely |really |so )*(?:messed up|messy|a mess|broken|wrong|weird|off|crooked|misplaced|out of place|disconnected|bad|ruined|not right|not connected)(?: now| again)?[\s,.;:]*(?:so |and |please |can you |could you )*(?:fix|repair|redo|correct|sort out|clean up|rebuild|straighten out) (?:it|them|that|this|these|those)\b", "tidyup the $1"),
            R(@"\b(?:fix|repair|redo|correct|sort out|clean up|rebuild|reconnect|straighten out|reorganize|refresh) (?:all )?(?:the |my |all the )?((?:walkway|path|road|street|building|house|shop|kiosk)s?)(?: up)?\b", "tidyup the $1"),
            // How long: "at least 200 metres long", "an endless road", "as long as an infinite highway"
            R(@"\b(?:at least|about|around|roughly|approximately|more than|over|up to|exactly|like|maybe) (\d+(?:\.\d+)?) ?(m|metres?|meters?)\b(?= (?:long|wide|longer|wider|tall|in length|in width))", "$1 $2"),
            R(@"\b(\d+) ?(m|metres?|meters?) in length\b", "$1 meters long"), R(@"\b(\d+) ?(m|metres?|meters?) in width\b", "$1 meters wide"),
            R(@"\b(?:an? )?(?:infinite(?:ly long)?|endless(?:ly long)?|never ?ending|unlimited|limitless) (road|street|highway|motorway|avenue|river|railway|wall|fence)\b", "a $1 as long as possible"),
            R(@"\b((?:road|street|highway|motorway|avenue|river|railway|wall|fence)s?) (?:infinite(?:ly long)?|endless(?:ly long)?|unlimited|limitless|never ?ending|go on forever|last forever|go(?:es)? on and on)\b", "$1 as long as possible"),
            R(@"\b(?:make|let|have) (the |my |this |that |all the )?((?:road|street|highway|motorway|avenue|river|railway)s?) (?:go on|continue|stretch|run|extend) (?:forever|endlessly|to the horizon|as far as (?:possible|it can|you can|the eye can see))\b", "make $1$2 as long as possible"),
            R(@",? (?:like )?(?:as if |like )?(?:make it )?(?:look )?(?:like )?(?:an? )?(?:unlimited|infinite|endless|never ?ending)(?: long)?(?: (?:highway|road|street|motorway))?(?:,? (?:infinite|endless|unlimited))?\s*[.!]?$", " as long as possible"),
            R(@"\b(very|really|super|extremely) long(?:,? (?:very|really|super|extremely) long)+\b", "very long"),
            // How wide
            R(@"\bmake (the |my |all the |all |this |that )?((?:road|street|highway|avenue|lane)s?) (?:have|with|be) (\d+|two|three|four|five|six|eight|ten) lanes\b", "make $1$2 $3 lanes"),
            R(@"\b(widen|broaden) (the |my |all the |all |this |that )?(\w+(?: \d+)?)\b", "make $2$3 wider"), R(@"\bnarrow (the |my |all the |this |that )(\w+(?: \d+)?)\b", "make $1$2 narrower"),
            R(@"\b(?:wide enough|big enough|large enough) (?:for|so|that|to)\b.*$", "wider"),
            // "make the cars two times smaller", "half the size"
            R(@"\b(?:two times|2 times|2x|twice) (?:smaller|as small|tinier)\b", "50 percent"), R(@"\b(?:three times|3 times|3x) (?:smaller|as small)\b", "33 percent"), R(@"\b(?:four times|4 times|4x) (?:smaller|as small)\b", "25 percent"), R(@"\b(?:two times|2 times|2x|twice) shorter\b", "half as long"),
            R(@"^(\W*(?:please |now |and |also |then |no,? |i mean )*)(all (?:the )?|every |each |the )(\w+) (\d+ percent|smaller|bigger|much smaller|much bigger|larger|taller|wider|longer)\W*$", "$1make $2$3 $4"),
            R(@"\b(?:a )?little more (smaller|bigger|larger|taller|longer|wider|narrower|higher|lower)\b", "a little $1"), R(@"\bmore (smaller|bigger|larger|taller|longer|wider|narrower)\b", "$1"),
        };

        public static string Breath(string text) { if (!string.IsNullOrWhiteSpace(text)) foreach (var (from, to) in Breaths) text = from.Replace(text, to); return text; }

        public static string City(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return text;
            text = Peopled.Replace(text, m => $"{Digits(m.Groups["n"].Value)} {m.Groups["h"].Value.ToLowerInvariant().TrimEnd('s')} {m.Groups["w"].Value}");
            foreach (var (from, to) in Wide) text = from.Replace(text, to);
            return text;
        }
    }
}
