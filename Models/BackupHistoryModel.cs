namespace BackUpExample.Models
{
    public class BackupHistoryModel
    {
        public int Id { get; set; }

        public string DatabaseName { get; set; }

        public string BackupFile { get; set; }

        public DateTime BackupDate { get; set; }

        public decimal BackupSizeMB { get; set; }
    }
}
