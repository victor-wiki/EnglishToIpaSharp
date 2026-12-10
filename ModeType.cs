using Microsoft.Data.Sqlite;
using SharpUtility.Helper;

namespace EnglishToIpaSharp
{
    public class ModeType
    {
        public string name { get; set; }

        public dynamic mode { get; set; }

        public ModeType(string mode)
        {
            this.name = mode;

            var location = LocationHelper.Location;

            if (mode.ToLower() == "sql")
            {
                string filePath = Path.Combine(location, "data/CMU_dict.db");

                SqliteConnection con = new SqliteConnection($"Data Source={filePath};");

                this.mode = con;
               
            }
            else if(mode.ToLower() == "json")
            {
                string filePath = Path.Combine(location, "data/CMU_dict.json");

                this.mode = FileHelper.ReadFileAsJson(filePath);
            }
        }

        public override string ToString()
        {
            return this.name;
        }
    }
}
