using SQLite;
using System;

namespace HMI_TemperatureControl
{
    public class PLCDataRecord
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        public string VariableID { get; set; }
        public string VariableName { get; set; }
        public float Value { get; set; }
        public DateTime Timestamp { get; set; }
    }
}
