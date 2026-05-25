using BackUpExample.Models;
using Microsoft.Data.SqlClient;
using System.Data;

namespace BackUpExample.Services
{
    public class SqlDatabaseHelper
    {
        private readonly IConfiguration _configuration;

        public SqlDatabaseHelper(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        private string GetConnection()
        {
            return _configuration.GetConnectionString("DBCS");
        }

        // ===============================
        // 1. GET ALL DATABASES
        // ===============================
        public List<DatabaseModel> GetDatabases()
        {
            List<DatabaseModel> databases = new List<DatabaseModel>();

            using (SqlConnection con = new SqlConnection(GetConnection()))
            {
                SqlCommand cmd = new SqlCommand("Sp_List_AllDatabases", con);
                cmd.CommandType = CommandType.StoredProcedure;

                con.Open();

                SqlDataReader reader = cmd.ExecuteReader();

                while (reader.Read())
                {
                    databases.Add(new DatabaseModel
                    {
                        DatabaseName = reader["DatabaseName"].ToString() ?? ""
                    });
                }
            }

            return databases;
        }

        // ===============================
        // 2. GET TABLES OF DATABASE
        // ===============================
        public List<TableModel> GetTables(string databaseName)
        {
            List<TableModel> tables = new List<TableModel>();

            using (SqlConnection con = new SqlConnection(GetConnection()))
            {
                string query = $@"
                SELECT TABLE_NAME
                FROM [{databaseName}].INFORMATION_SCHEMA.TABLES
                WHERE TABLE_TYPE='BASE TABLE'
                ORDER BY TABLE_NAME";

                SqlCommand cmd = new SqlCommand(query, con);

                con.Open();

                SqlDataReader reader = cmd.ExecuteReader();

                while (reader.Read())
                {
                    tables.Add(new TableModel
                    {
                        TableName = reader["TABLE_NAME"].ToString() ?? ""
                    });
                }
            }

            return tables;
        }

        // ===============================
        // 3. DATABASE SIZE DISPLAY
        // ===============================
        public List<DatabaseSizeModel> GetDatabaseSizes()
        {
            List<DatabaseSizeModel> list = new List<DatabaseSizeModel>();

            string query = @"
            SELECT 
                d.name AS DatabaseName,
                SUM(mf.size) * 8 / 1024 AS SizeMB
            FROM sys.databases d
            JOIN sys.master_files mf 
            ON d.database_id = mf.database_id
            GROUP BY d.name";

            using (SqlConnection con = new SqlConnection(GetConnection()))
            {
                SqlCommand cmd = new SqlCommand(query, con);

                con.Open();

                SqlDataReader dr = cmd.ExecuteReader();

                while (dr.Read())
                {
                    list.Add(new DatabaseSizeModel
                    {
                        DatabaseName = dr["DatabaseName"].ToString(),
                        SizeMB = Convert.ToDecimal(dr["SizeMB"])
                    });
                }
            }

            return list;
        }

        // ===============================
        // 4. BACKUP DATABASE
        // ===============================
        public bool BackupDatabase(string databaseName, string backupPath)
        {
            try
            {
                // AUTO FOLDER CREATION
                if (!Directory.Exists(backupPath))
                    Directory.CreateDirectory(backupPath);

                using (SqlConnection con = new SqlConnection(GetConnection()))
                {
                    SqlCommand cmd = new SqlCommand("sp_backdatabase", con);
                    cmd.CommandType = CommandType.StoredProcedure;

                    cmd.Parameters.AddWithValue("@location", backupPath);
                    cmd.Parameters.AddWithValue("@dbname", databaseName);

                    con.Open();

                    cmd.ExecuteNonQuery();
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        // ===============================
        // 5. BACKUP MULTIPLE DATABASES
        // ===============================
        public void BackupMultipleDatabases(List<string> databases, string path)
        {
            foreach (var db in databases)
            {
                BackupDatabase(db, path);
            }
        }

        // ===============================
        // 6. BACKUP MULTIPLE TABLES
        // ===============================
        public void BackupMultipleTables(string database, List<string> tables, string path)
        {
            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            using (SqlConnection con = new SqlConnection(GetConnection()))
            {
                con.Open();

                foreach (var table in tables)
                {
                    string file = Path.Combine(path, $"{database}_{table}.sql");

                    string query = $@"
                    SELECT * INTO [{database}].dbo.Backup_{table}
                    FROM [{database}].dbo.{table}";

                    SqlCommand cmd = new SqlCommand(query, con);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        // ===============================
        // 7. SAVE BACKUP HISTORY
        // ===============================
        public void SaveBackupHistory(string db, string file, decimal size)
        {
            string query = @"
            INSERT INTO BackupHistory(DatabaseName,BackupFile,BackupDate,BackupSizeMB)
            VALUES(@db,@file,GETDATE(),@size)";

            using (SqlConnection con = new SqlConnection(GetConnection()))
            {
                SqlCommand cmd = new SqlCommand(query, con);

                cmd.Parameters.AddWithValue("@db", db);
                cmd.Parameters.AddWithValue("@file", file);
                cmd.Parameters.AddWithValue("@size", size);

                con.Open();

                cmd.ExecuteNonQuery();
            }
        }

        // ===============================
        // 8. BACKUP HISTORY GRID
        // ===============================
        public List<BackupHistoryModel> GetBackupHistory()
        {
            List<BackupHistoryModel> list = new List<BackupHistoryModel>();

            using (SqlConnection con = new SqlConnection(GetConnection()))
            {
                string query = @"
        SELECT 
            ROW_NUMBER() OVER (ORDER BY bs.backup_finish_date DESC) AS Id,
            bs.database_name AS DatabaseName,
            bmf.physical_device_name AS BackupFile,
            bs.backup_finish_date AS BackupDate,
            CAST(bs.backup_size / 1024.0 / 1024.0 AS DECIMAL(18,2)) AS BackupSizeMB
        FROM msdb.dbo.backupset bs
        INNER JOIN msdb.dbo.backupmediafamily bmf 
            ON bs.media_set_id = bmf.media_set_id
        WHERE bs.database_name NOT IN ('master','model','msdb','tempdb')
        ORDER BY bs.backup_finish_date DESC";

                SqlCommand cmd = new SqlCommand(query, con);

                con.Open();

                SqlDataReader dr = cmd.ExecuteReader();

                while (dr.Read())
                {
                    list.Add(new BackupHistoryModel
                    {
                        Id = Convert.ToInt32(dr["Id"]),
                        DatabaseName = dr["DatabaseName"].ToString(),
                        BackupFile = dr["BackupFile"].ToString(),
                        BackupDate = Convert.ToDateTime(dr["BackupDate"]),
                        BackupSizeMB = Convert.ToDecimal(dr["BackupSizeMB"])
                    });
                }

                dr.Close();
            }

            return list;
        }
        // ===============================
        // 9. DOWNLOAD BACKUP FILE
        // ===============================
        public byte[] DownloadBackup(string filePath)
        {
            return File.ReadAllBytes(filePath);
        }

        // ===============================
        // 10. RESTORE DATABASE
        // ===============================
        public bool RestoreDatabase(string databaseName, string backupFile)
        {
            try
            {
                using (SqlConnection con = new SqlConnection(GetConnection()))
                {
                    con.Open();

                    // Step 1: Get logical file names from backup
                    string fileListQuery = $"RESTORE FILELISTONLY FROM DISK = '{backupFile}'";

                    SqlCommand cmd = new SqlCommand(fileListQuery, con);

                    DataTable dt = new DataTable();
                    SqlDataAdapter da = new SqlDataAdapter(cmd);
                    da.Fill(dt);

                    string logicalDataName = "";
                    string logicalLogName = "";

                    foreach (DataRow row in dt.Rows)
                    {
                        if (row["Type"].ToString() == "D")
                            logicalDataName = row["LogicalName"].ToString();

                        if (row["Type"].ToString() == "L")
                            logicalLogName = row["LogicalName"].ToString();
                    }

                    // Step 2: Get SQL Server data folder
                    string dataPathQuery =
                    "SELECT SERVERPROPERTY('InstanceDefaultDataPath')";

                    SqlCommand pathCmd = new SqlCommand(dataPathQuery, con);
                    string dataPath = pathCmd.ExecuteScalar().ToString();

                    string mdfPath = dataPath + databaseName + ".mdf";
                    string ldfPath = dataPath + databaseName + "_log.ldf";

                    // Step 3: Set database to single user (overwrite)
                    string singleUser =
                    $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE";

                    new SqlCommand(singleUser, con).ExecuteNonQuery();

                                        // Step 4: Restore database
                                        string restoreQuery = $@"
                    RESTORE DATABASE [{databaseName}]
                    FROM DISK = '{backupFile}'
                    WITH 
                    MOVE '{logicalDataName}' TO '{mdfPath}',
                    MOVE '{logicalLogName}' TO '{ldfPath}',
                    REPLACE,
                    RECOVERY";

                    new SqlCommand(restoreQuery, con).ExecuteNonQuery();

                    // Step 5: Set database back to multi user
                    string multiUser =
                    $"ALTER DATABASE [{databaseName}] SET MULTI_USER";

                    new SqlCommand(multiUser, con).ExecuteNonQuery();
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        // ===============================
        // 11. RESTORE AS NEW DATABASE
        // ===============================
        public bool RestoreDatabaseAs(string newDatabaseName, string backupFilePath)
        {
            try
            {
                using (SqlConnection con = new SqlConnection(GetConnection()))
                {
                    con.Open();

                    string query = $@"
            RESTORE DATABASE [{newDatabaseName}]
            FROM DISK = @backupFile
            WITH REPLACE";

                    SqlCommand cmd = new SqlCommand(query, con);

                    cmd.Parameters.AddWithValue("@backupFile", backupFilePath);

                    cmd.CommandTimeout = 0;

                    cmd.ExecuteNonQuery();
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        // ===============================
        // 12. LIST BACKUP FILES
        // ===============================
        public List<string> GetBackupFiles(string backupFolder)
        {
            List<string> files = new List<string>();

            if (Directory.Exists(backupFolder))
            {
                files = Directory
                        .GetFiles(backupFolder, "*.bak")
                        .Select(Path.GetFileName)
                        .ToList();
            }

            return files;
        }
    }
}