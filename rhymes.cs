using Microsoft.Data.Sqlite;

namespace EnglishToIpaSharp
{
    public class rhymes
    {
        public static string remove_onset(string word_in)
        {
            var phone_list = transcribe.get_cmu([word_in])[0][0].Split(' ');

            int i = 0;

            foreach(var phoneme in phone_list)
            {
                if(phoneme.Contains("1"))
                {
                    return string.Join(" ", phone_list.Skip(i));
                }

                i++;
            }

            return null;
        }

        public static dynamic get_rhymes(string word, string mode = "sql")
        {
            var items = word.Split(' ');

            if(items.Length>1)
            {
                return items.Select(w => get_rhymes(w)).ToList();
            }

            var phones = remove_onset(transcribe.preprocess(word));
            var phones_full = transcribe.get_cmu([transcribe.preprocess(word)])[0][0];

            var asset = new ModeType(mode : mode).mode;

            if(mode == "sql")
            {
                string sql = $"SELECT word FROM dictionary WHERE phonemes LIKE '%{phones}' AND NOT word='{word}' AND NOT phonemes='{phones_full}'";

                List<string> list = new List<string>();

                // also don't return results that are the same but spelled differently
                using (var conn = asset as SqliteConnection)
                {
                    conn.Open();

                    var cmd = (asset as SqliteConnection).CreateCommand();

                    cmd.CommandText = sql;
                    var reader = cmd.ExecuteReader();

                    while (reader.Read())
                    {
                        string w = reader["word"].ToString();                      

                        list.Add(w);
                    }
                }

                return list.ToHashSet().OrderBy(item => item).ToList();
            }
            else if(mode == "json")
            {
                var r_list = new List<string>();

                foreach(var (key, val) in (asset as Dictionary<string,dynamic>))
                {
                    foreach(string v in val as IEnumerable<string>)
                    {
                        if(v.EndsWith(phones) && word != key && v != phones_full)
                        {
                            r_list.Add(key);
                        }
                    }
                }

                return r_list.ToHashSet().OrderBy(item => item).ToList();
            }

            return new List<string>();
        }
    }
}
