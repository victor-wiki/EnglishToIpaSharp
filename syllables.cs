using SharpUtility.Helper;
using System.Text.RegularExpressions;

namespace EnglishToIpaSharp
{
    public class syllables
    {
        // list of adjacent vowel symbols that constitute separate nuclei
        public static List<List<string>> hiatus = [["er", "iy"], ["iy", "ow"], ["uw", "ow"], ["iy", "ah"], ["iy", "ey"], ["uw", "eh"], ["er", "eh"]];

        public static Dictionary<string, dynamic> PHONES => FileHelper.ReadFileAsJson(Path.Combine(LocationHelper.Location, "data/phones.json"));

        /// <summary>
        /// count syllables based on CMU transcription
        /// </summary>
        /// <param name="word"></param>
        /// <returns></returns>
        public static int cmu_syllable_count(string word)
        {
            var words = Regex.Replace(word, @"\d", "").Split(' ');

            if (words[0].Contains("__IGNORE__"))
            {
                return 0;
            }
            else
            {
                var nuclei = 0;

                int i = 0;

                foreach(var sym in words)
                {
                    int index = i - 1;

                    var w = index == -1 ? words.LastOrDefault() : words[i - 1];

                    var prev_phone = PHONES[w];
                    var prev_sym = w;

                    if(PHONES[sym] == "vowel")
                    {
                        if(i > 0 && !(prev_phone == "vowel") || i == 0)
                        {
                            nuclei += 1;
                        }
                        else if (hiatus.Any(item => item.SequenceEqual([prev_sym, sym])))
                        {
                            nuclei += 1;
                        }
                    }                    

                    i++;
                }

                return nuclei;
            }
        }

        /// <summary>
        /// transcribes a regular word to CMU to fetch syllable count
        /// </summary>
        /// <param name="word"></param>
        /// <param name="db_type"></param>
        /// <returns></returns>
        public static dynamic syllable_count(string word, string db_type = "sql")
        {
            var items = word.Split(' ');

            if(items.Length>1)
            {
                return word.Split(' ').Select(w => syllable_count(w)).ToList();
            }

            var result = transcribe.get_cmu([transcribe.preprocess(word)], db_type: db_type);

            return cmu_syllable_count(result[0][0]);
        }
    }
}
