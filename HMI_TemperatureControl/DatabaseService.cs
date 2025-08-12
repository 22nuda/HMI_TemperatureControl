using SQLite;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Maui.Storage;

namespace HMI_TemperatureControl
{
    public class DatabaseService
    {
        private readonly SQLiteAsyncConnection _db;

        public DatabaseService()
        {
            string dbPath = Path.Combine(FileSystem.AppDataDirectory, "plcdata.db");
            _db = new SQLiteAsyncConnection(dbPath);
            _db.CreateTableAsync<PLCDataRecord>().Wait();
        }

        public Task InsertRecordAsync(PLCDataRecord record) => _db.InsertAsync(record);

        public Task<List<PLCDataRecord>> GetAllRecordsAsync() => _db.Table<PLCDataRecord>().ToListAsync();
    }
}
