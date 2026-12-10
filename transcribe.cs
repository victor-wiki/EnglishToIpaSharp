using Microsoft.Data.Sqlite;
using SharpUtility.Helper;
using System.Data;
using System.Text.RegularExpressions;

namespace EnglishToIpaSharp
{
    public class transcribe
    {
        /// <summary>
        /// Returns a string of words stripped of punctuation
        /// </summary>
        /// <param name="words"></param>
        /// <returns></returns>
        public static string preprocess(string words)
        {
            var punct_str = @"!""#$%&\'()*+,-./:;<=>/?@[\\]^_`{|}~«» ";

            return string.Join(" ", words.Split(' ').Select(w => w.Trim(punct_str.ToCharArray()).ToLower()));
        }

        /// <summary>
        /// converts words to IPA and finds punctuation before and after the word.
        /// </summary>
        /// <param name="words"></param>
        /// <returns></returns>
        public static List<List<string>> preserve_punc(string words)
        {
            var words_preserved = new List<List<string>>();

            foreach (var w in words.Split(' '))
            {
                List<string> punct_list = ["", preprocess(w), ""];

                var before = Regex.Match(w, @"^([^A-Za-z0-9]+)[A-Za-z]");
                var after = Regex.Match(w, @"[A-Za-z]([^A-Za-z0-9]+)$");

                if (before.Success)
                {
                    punct_list[0] = before.Groups[1].Value;
                }

                if (after.Success)
                {
                    punct_list[2] = after.Groups[1].Value;
                }

                words_preserved.Add(punct_list);
            }

            return words_preserved;
        }

        /// <summary>
        /// places surrounding punctuation back on center on a list of preserve_punc triples
        /// </summary>
        /// <param name="triple"></param>
        /// <param name="as_str"></param>
        /// <returns></returns>
        public static dynamic apply_punct(List<string> triple, bool as_str = false)
        {
            if (ObjectHelper.IsList(triple[0]))
            {
                int i = 0;

                foreach (var t in triple)
                {
                    triple[i] = string.Join("", triple[i]);

                    i++;
                }

                if (as_str)
                {
                    return string.Join(" ", triple);
                }
            }

            if (as_str)
            {
                return string.Join("", triple);
            }

            return new List<string>() { string.Join("", triple) };
        }

        /// <summary>
        /// Get the IPA transcription of word with the original punctuation marks
        /// </summary>
        /// <param name="original"></param>
        /// <param name="transcription"></param>
        /// <returns></returns>
        private static List<List<string>> _punct_replace_word(List<List<string>> original, List<List<string>> transcription)
        {
            for (var i = 0; i < transcription.Count; i++)
            {
                var trans_list = transcription[i];

                for (var j = 0; j < trans_list.Count; j++)
                {
                    var item = trans_list[j];

                    var triple = EnumerableHelper.Concat([original[i][0]], [item], [original[i][2]]).ToList();

                    transcription[i][j] = apply_punct(triple, as_str: true);

                }
            }

            return transcription;
        }

        /// <summary>
        /// fetches a list of words from the database
        /// </summary>
        /// <param name="words_in"></param>
        /// <param name="db_type"></param>
        /// <returns></returns>
        public static Dictionary<string, List<string>> fetch_words(List<string> words_in, string db_type = "sql")
        {
            var asset = (new ModeType(mode: db_type)).mode;

            if (db_type.ToLower() == "sql")
            {
                Dictionary<string, List<string>> d = new Dictionary<string, List<string>>();

                string items = string.Join(",", words_in.Select(item => $"'{item.Replace("'", "''")}'"));

                string sql = $"SELECT word, phonemes FROM dictionary WHERE word IN ({items})";

                using (var conn = asset as SqliteConnection)
                {
                    conn.Open();

                    var cmd = (asset as SqliteConnection).CreateCommand();

                    cmd.CommandText = sql;
                    var reader = cmd.ExecuteReader();

                    while (reader.Read())
                    {
                        string word = reader["word"].ToString();
                        string phonemes = reader["phonemes"].ToString();

                        if (!d.ContainsKey(word))
                        {
                            d[word] = new List<string>() { phonemes };
                        }
                        else
                        {
                            d[word].Add(phonemes);
                        }
                    }
                }

                return d;
            }
            else if (db_type.ToLower() == "json")
            {
                var words = new Dictionary<string, List<string>>();

                var dict = asset as Dictionary<string, dynamic>;

                foreach (var (k, v) in dict)
                {
                    var value = v as IEnumerable<string>;

                    if (!words.ContainsKey(k))
                    {
                        words.Add(k, value.ToList());
                    }
                    else
                    {
                        words[k].AddRange(value);
                    }
                }

                return words;
            }

            return new Dictionary<string, List<string>>();
        }

        /// <summary>
        /// query the SQL database for the words and return the phonemes in the order of user_in
        /// </summary>
        /// <param name="tokens_in"></param>
        /// <param name="db_type"></param>
        /// <returns></returns>
        public static List<List<string>> get_cmu(List<string> tokens_in, string db_type = "sql")
        {
            var result = fetch_words(tokens_in, db_type);

            var ordered = new List<List<string>>();

            foreach (var word in tokens_in)
            {
                var this_word = result.Where(item => item.Key == word).Select(item => item.Value).ToList();

                if (this_word.Count > 0)
                {
                    ordered.Add(this_word[0]);
                }
                else
                {
                    ordered.Add(["__IGNORE__" + word]);
                }
            }

            return ordered;
        }

        /// <summary>
        /// converts the CMU word lists into IPA transcriptions
        /// </summary>
        /// <param name="cmu_list"></param>
        /// <param name="mark"></param>
        /// <param name="stress_marking"></param>
        /// <returns></returns>
        public static List<List<string>> cmu_to_ipa(List<List<string>> cmu_list, bool mark = true, string stress_marking = "all")
        {
            // cmu_list = [[x[0].replace("ah1", "q1").replace("ah0", "+0")] for x in cmu_list]
            foreach (var i in RangeHelper.GetRange(0, cmu_list.Count))
            {
                foreach (var j in RangeHelper.GetRange(0, cmu_list[i].Count))
                {
                    cmu_list[i][j] = cmu_list[i][j].Replace("ah1", "q1").Replace("ah0", "+0");
                }
            }

            var symbols = new Dictionary<string, string>()
            {
               {"a","ə" }, {"ey", "eɪ"}, {"aa", "ɑ"}, {"ae", "æ"}, {"+", "ə"}, {"ao", "ɔ"}, {"q", "ʌ"},
               {"aw", "aʊ"}, {"ay", "aɪ"}, {"ch", "ʧ"}, {"dh", "ð"}, {"eh", "ɛ"}, {"er", "ər"},
               {"hh", "h"}, {"ih", "ɪ"}, {"jh", "ʤ"}, {"ng", "ŋ"},  {"ow", "oʊ"}, {"oy", "ɔɪ"},
               {"sh", "ʃ"}, {"th", "θ"}, {"uh", "ʊ"}, {"uw", "u"}, {"zh", "ʒ"}, {"iy", "i"}, {"y", "j"}
            };

            var final_list = new List<List<string>>();  // the final list of IPA tokens to be returned

            foreach (var word_list in cmu_list)
            {
                var ipa_word_list = new List<string>();  // the word list for each word

                for (var i = 0; i < word_list.Count; i++)
                {
                    string word = word_list[i];

                    if (stress_marking is not null)
                    {
                        word = stress.find_stress(word, type: stress_marking);
                    }
                    else
                    {
                        if (Regex.Replace(word.Replace("__IGNORE__", ""), @"\d*", "") == "")
                        {
                            // do not delete token if it's all numbers
                        }
                        else
                        {
                            word = Regex.Replace(word, @"[0-9]", "");
                        }
                    }

                    var ipa_form = "";

                    if (word.StartsWith("__IGNORE__"))
                    {
                        ipa_form = word.Replace("__IGNORE__", "");

                        // mark words we couldn't transliterate with an asterisk:
                        if (mark)
                        {
                            if (!(Regex.Replace(ipa_form, @"\d*", "") == ""))
                            {
                                ipa_form += "*";
                            }
                        }
                    }
                    else
                    {
                        foreach (var piece in word.Split(' '))
                        {
                            var marked = false;
                            var unmarked = piece;

                            string m = null;

                            if (ArrayHelper.GetArray("ˈ", "ˌ").Contains(piece[0].ToString()))
                            {
                                marked = true;
                                m = piece[0].ToString();
                                unmarked = piece.Substring(1);
                            }

                            if (symbols.ContainsKey(unmarked))
                            {
                                if (marked)
                                {
                                    ipa_form += m + symbols[unmarked];
                                }
                                else
                                {
                                    ipa_form += symbols[unmarked];
                                }
                            }
                            else
                            {
                                ipa_form += piece;
                            }
                        }
                    }

                    List<List<string>> swap_list = [["ˈər", "əˈr"], ["ˈie", "iˈe"]];

                    foreach (var sym in swap_list)
                    {
                        if (!ipa_form.StartsWith(sym[0]))
                        {
                            ipa_form = ipa_form.Replace(sym[0], sym[1]);
                        }
                    }

                    ipa_word_list.Add(ipa_form);
                }

                final_list.Add(ipa_word_list);
            }

            return final_list;
        }

        /// <summary>
        /// Returns only the one result for a query. If multiple entries for words are found, only the first is used.
        /// </summary>
        /// <param name="ipa_list"></param>
        /// <returns></returns>
        public static string get_top(List<List<string>> ipa_list)
        {
            return string.Join(" ", ipa_list.Select(word_list => word_list[0]));
        }

        /// <summary>
        /// utilizes an algorithm to discover and return all possible combinations of IPA transcriptions
        /// </summary>
        /// <param name="ipa_list"></param>
        /// <returns></returns>
        public static List<string> get_all(List<List<string>> ipa_list)
        {
            var final_size = 1;

            foreach (var word_list in ipa_list)
            {
                final_size *= word_list.Count;
            }

            var list_all = Enumerable.Repeat("", final_size).ToList();

            foreach (var i in RangeHelper.GetRange(ipa_list.Count))
            {
                float swtich_rate = 0;

                if (i == 0)
                {
                    swtich_rate = (float)(final_size * 1.0 / ipa_list[i].Count);
                }
                else
                {
                    swtich_rate /= ipa_list[i].Count;
                }

                var k = 0;

                foreach (var j in RangeHelper.GetRange(final_size))
                {
                    if ((j + 1) % (int)(swtich_rate) == 0)
                    {
                        k += 1;
                    }

                    if (k == ipa_list[i].Count)
                    {
                        k = 0;
                    }

                    list_all[j] = list_all[j] + ipa_list[i][k] + " ";
                }
            }

            var sortedItems = list_all.Select(sent => string.Join("", sent.SkipLast(1))).OrderBy(item => item).ToList();

            return sortedItems;
        }

        /// <summary>
        /// Returns a list of all the discovered IPA transcriptions for each word.
        /// </summary>
        /// <param name="words_in"></param>
        /// <param name="keep_punct"></param>
        /// <param name="stress_marks"></param>
        /// <param name="db_type"></param>
        /// <returns></returns>
        public static List<List<string>> ipa_list(dynamic words_in, bool keep_punct = true, string stress_marks = "both", string db_type = "sql")
        {
            var words = words_in is string ? (words_in as string).Split(' ').Select(w => preserve_punc(w.ToLower())[0]).ToList()
                : (words_in as List<string>).Select(w => preserve_punc(w.ToLower())[0]).ToList();

            var cmu = get_cmu(words.Select(w => w[1].ToString()).ToList(), db_type: db_type);
            var ipa = cmu_to_ipa(cmu, stress_marking: stress_marks);

            if (keep_punct)
            {
                ipa = _punct_replace_word(words, ipa);
            }

            return ipa;
        }

        /// <summary>
        /// checks if a word is in the CMU dictionary. Doesn't strip punctuation.
        /// If given more than one word, returns True only if all words are present.
        /// </summary>
        /// <param name="word"></param>
        /// <param name="db_type"></param>
        /// <returns></returns>
        public static bool isin_cmu(dynamic word, string db_type = "sql")
        {
            List<string> words = null;

            if (word is string str)
            {
                words = str.Split(' ').Select(w => preprocess(w)).ToList();
            }
            else
            {
                words = word as List<string>;
            }

            var results = fetch_words(words, db_type);

            var as_set = results.Select(t => t.Key).ToHashSet();

            return as_set.Count == words.ToHashSet().Count;
        }

        /// <summary>
        /// et any words that contain the IPA string. Returns the word and the IPA as a list.
        /// </summary>
        /// <param name="ipa"></param>
        /// <param name="db_type"></param>
        /// <returns></returns>
        public static List<(string, string)> contains(string ipa, string db_type = "sql")
        {
            List<(string, string)> result = new List<(string, string)>();

            var asset = new ModeType(mode: db_type).mode;

            if (db_type.ToLower() == "sql")
            {
                string sql = $"SELECT word, ipa FROM eng_ipa WHERE REPLACE(REPLACE(ipa, 'ˌ', ''), 'ˈ', '')  LIKE '%ipa%'";

                using (var con = asset as SqliteConnection)
                {
                    con.Open();

                    var cmd = con.CreateCommand();
                    cmd.CommandText = sql;

                    var reader = cmd.ExecuteReader();

                    while (reader.Read())
                    {
                        string word = reader["word"].ToString();
                        string _ipa = reader["ipa"].ToString();

                        result.Add((word, _ipa));
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// takes either a string or list of English words and converts them to IPA
        /// </summary>
        /// <param name="text"></param>
        /// <param name="retrieve_all"></param>
        /// <param name="keep_punct"></param>
        /// <param name="stress_marks"></param>
        /// <param name="mode"></param>
        /// <returns></returns>
        public static dynamic convert(string text, bool retrieve_all = false, bool keep_punct = true, string stress_marks = "both", string mode = "sql")
        {
            var ipa = ipa_list(words_in: text, keep_punct: keep_punct, stress_marks: stress_marks, db_type: mode);

            return retrieve_all ? get_all(ipa) : get_top(ipa);
        }

        /// <summary>
        /// Forces use of JSON database for fetching phoneme data.
        /// </summary>
        /// <param name="text"></param>
        /// <param name="retrieve_all"></param>
        /// <param name="keep_punct"></param>
        /// <param name="stress_marks"></param>
        /// <returns></returns>
        public static dynamic jonvert(string text, bool retrieve_all = false, bool keep_punct = true, string stress_marks = "both")
        {
            return convert(text, retrieve_all, keep_punct, stress_marks, mode: "json");
        }
    }
}
