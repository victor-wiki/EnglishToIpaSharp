using Newtonsoft.Json;
using SharpUtility.Helper;
using System.Text.RegularExpressions;

namespace EnglishToIpaSharp
{
    public class stress
    {
        /// <summary>
        /// Creates the phones.json file in the resources directory from the phones.txt source file from CMU
        /// </summary>
        public static void create_phones_json()
        {
            var phones_dict = new Dictionary<string, string>();

            // source link: http://svn.code.sf.net/p/cmusphinx/code/trunk/cmudict/cmudict-0.7b.phones
            string filePath = Path.Combine(LocationHelper.Location, "data/CMU/cmudict-0.7b.phones.txt");
            var phones_txt = File.ReadAllLines(filePath, System.Text.Encoding.UTF8);

            foreach (var line in phones_txt)
            {
                var items = line.Split('\t');

                phones_dict[items[0].ToLower()] = items[1].Replace("\n", "");
            }

            string phonesFilePath = Path.Combine(LocationHelper.Location, "data/phones.txt");

            var phones_json = JsonConvert.SerializeObject(phones_dict);

            File.WriteAllText(phonesFilePath, phones_json, System.Text.Encoding.UTF8);
        }

        /// <summary>
        /// Determine the kind of stress that should be evaluated
        /// </summary>
        /// <param name="stress"></param>
        /// <returns></returns>
        public static Dictionary<string, string> stress_type(string stress)
        {
            stress = stress.ToLower();

            var @default = new Dictionary<string, string>() { { "1", "ˈ" }, { "2", "ˌ" } };

            if (stress == "primary")
            {
                return new Dictionary<string, string>() { { "1", "ˈ" } };
            }
            else if (stress == "secondary")
            {
                return new Dictionary<string, string>() { { "2", "ˌ" } };
            }
            else if (stress == "both" || stress == "all")
            {
                return @default;
            }
            else if (stress.ToLower() == "none" || string.IsNullOrEmpty(stress))
            {
                return new Dictionary<string, string>();
            }
            else
            {
                LogHelper.LogWarnning("WARNING: stress type parameter " + stress + " not recognized.");

                // Use default stress
                return @default;
            }
        }

        public static Dictionary<string, dynamic> phones => FileHelper.ReadFileAsJson(Path.Combine(LocationHelper.Location, "data/phones.json"));

        /// <summary>
        /// Convert stress marking numbers from CMU into actual stress markings
        /// </summary>
        /// <param name="word">the CMU word string to be evaluated for stress markings</param>
        /// <param name="type">type of stress to be evaluated (primary, secondary, or both)</param>
        /// <returns></returns>
        public static string find_stress(string word, string type = "all")
        {
            var syll_count = syllables.cmu_syllable_count(word);

            if (!word.StartsWith("__IGNORE__") && syll_count > 1)
            {
                var symbols = word.Split(' ');
                var stress_map = stress_type(type);
                var new_word = new List<string>();
                List<string> clusters = ["sp", "st", "sk", "fr", "fl"];
                List<string> stop_set = ["nasal", "fricative", "vowel"]; // stop searching for where stress starts if these are encountered

                // for each CMU symbol
                foreach (var c in symbols)
                {
                    // if the last character is a 1 or 2 (that means it has stress, and we want to evaluate it)
                    if (stress_map.Keys.Contains(c.LastOrDefault().ToString()))
                    {
                        // if the new_word list is empty
                        if (new_word.Count == 0)
                        {
                            // append to new_word the CMU symbol, replacing numbers with stress marks
                            new_word.Add(Regex.Replace(stress_map[Regex.Match(c, @"\d").Value] + c, @"\d", ""));
                        }
                        else
                        {
                            var stress_mark = stress_map[c.LastOrDefault().ToString()];

                            var placed = false;
                            var hiatus = false;

                            new_word.Reverse();  // flip the word and backtrack through symbols

                            for (var i = 0; i < new_word.Count; i++)
                            {
                                var sym = new_word[i];

                                sym = Regex.Replace(sym, @"[0-9ˈˌ]", "");

                                var w = i - 1 == -1 ? new_word.LastOrDefault() : new_word[i - 1];

                                var prev_sym = Regex.Replace(w, @"[0-9ˈˌ]", "");
                                var prev_phone = phones[Regex.Replace(w, @"[0-9ˈˌ]", "")];

                                if (stop_set.Contains(phones[sym]) || (i > 0 && prev_phone == "stop") || ArrayHelper.GetArray("er", "w", "j").Contains(sym))
                                {
                                    if (clusters.Contains(sym + prev_sym))
                                    {
                                        new_word[i] = stress_mark + new_word[i];
                                    }
                                    else if (!(prev_phone == "vowel") && i > 0)
                                    {
                                        if (i - 1 == -1)
                                        {
                                            new_word[new_word.Count - 1] = stress_mark + w;
                                        }
                                        else
                                        {
                                            new_word[i - 1] = stress_mark + w;
                                        }
                                    }
                                    else
                                    {
                                        if (phones[sym] == "vowel")
                                        {
                                            hiatus = true;

                                            new_word = EnumerableHelper.Concat([stress_mark + Regex.Replace(c.ToString(), @"[0-9ˈˌ]", "")], new_word).ToList();
                                        }
                                        else
                                        {
                                            new_word[i] = stress_mark + new_word[i];
                                        }
                                    }

                                    placed = true;
                                    break;
                                }
                            }

                            if (!placed)
                            {
                                if (new_word.Count > 0)
                                {
                                    new_word[new_word.Count - 1] = stress_mark + new_word[new_word.Count - 1];
                                }
                            }

                            new_word.Reverse();

                            if (!hiatus)
                            {
                                new_word.Add(Regex.Replace(c.ToString(), @"\d", ""));
                            }
                        }
                    }
                    else
                    {
                        if(c.StartsWith("__IGNORE__"))
                        {
                            new_word.Add(c);
                        }
                        else
                        {
                            new_word.Add(Regex.Replace(c, @"\d", ""));
                        }
                    }
                }

                return string.Join(" ", new_word);
            }
            else
            {
                if (word.StartsWith("__IGNORE__"))
                {
                    return word;
                }
                else
                {
                    return Regex.Replace(word, @"[0-9]", "");
                }
            }
        }
    }
}
