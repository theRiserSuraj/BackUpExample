using BackUpExample.Models;
using BackUpExample.Services;
using Microsoft.AspNetCore.Mvc;

namespace BackUpExample.Controllers
{
    public class BackupController : Controller
    {
        private readonly SqlDatabaseHelper _helper;

        private readonly string backupFolder = @"D:\SQLBackups\";

        public BackupController(SqlDatabaseHelper helper)
        {
            _helper = helper;
        }

        // ===============================
        // DASHBOARD
        // ===============================
        public IActionResult Index()
        {
            var databases = _helper.GetDatabases();
            var dbSizes = _helper.GetDatabaseSizes();
            var history = _helper.GetBackupHistory();

            ViewBag.DatabaseSizes = dbSizes;
            ViewBag.BackupHistory = history;

            return View(databases);
        }

        // ===============================
        // CASCADING TABLE DROPDOWN
        // ===============================
        public JsonResult GetTables(string databaseName)
        {
            var tables = _helper.GetTables(databaseName);
            return Json(tables);
        }

        // ===============================
        // BACKUP SINGLE DATABASE
        // ===============================
        [HttpPost]
        public IActionResult BackupDatabase(string databaseName, string backupPath)
        {
            if (string.IsNullOrEmpty(backupPath))
                backupPath = backupFolder;

            bool result = _helper.BackupDatabase(databaseName, backupPath);

            TempData["msg"] = result
                ? "Database Backup Created Successfully!"
                : "Database Backup Failed.";

            return RedirectToAction("Index");
        }

        // ===============================
        // BACKUP MULTIPLE DATABASES
        // ===============================
        [HttpPost]
        public IActionResult BackupMultipleDatabases(List<string> databases, string backupPath)
        {
            if (string.IsNullOrEmpty(backupPath))
                backupPath = backupFolder;

            _helper.BackupMultipleDatabases(databases, backupPath);

            TempData["msg"] = "Multiple database backups completed.";

            return RedirectToAction("Index");
        }

        // ===============================
        // BACKUP MULTIPLE TABLES
        // ===============================
        [HttpPost]
        public IActionResult BackupMultipleTables(string databaseName, List<string> tables, string backupPath)
        {
            if (string.IsNullOrEmpty(backupPath))
                backupPath = backupFolder;

            _helper.BackupMultipleTables(databaseName, tables, backupPath);

            TempData["msg"] = "Table backups completed.";

            return RedirectToAction("Index");
        }

        // ===============================
        // BACKUP HISTORY GRID
        // ===============================
        public IActionResult BackupHistory()
        {
            var history = _helper.GetBackupHistory();
            return View(history);
        }

        // ===============================
        // DOWNLOAD BACKUP FILE
        // ===============================
        public IActionResult Download(string file)
        {
            string fullPath = Path.Combine(backupFolder, file);

            if (!System.IO.File.Exists(fullPath))
                return NotFound();

            byte[] fileBytes = _helper.DownloadBackup(fullPath);

            return File(fileBytes, "application/octet-stream", file);
        }

        // ===============================
        // LIST BACKUP FILES (FOR RESTORE)
        // ===============================
        public JsonResult GetBackupFiles()
        {
            var files = _helper.GetBackupFiles(backupFolder);
            return Json(files);
        }

        // ===============================
        // RESTORE DATABASE
        // ===============================
        [HttpPost]
        public IActionResult RestoreDatabase(string databaseName, string backupFile)
        {
            string fullPath = @"D:\SQLBackups\" + backupFile;

            bool result = _helper.RestoreDatabase(databaseName, fullPath);

            if (result)
                TempData["msg"] = "Database restored successfully!";
            else
                TempData["msg"] = "Restore failed.";

            return RedirectToAction("Index");
        }

        // ===============================
        // RESTORE AS NEW DATABASE
        // ===============================
        [HttpPost]
        public IActionResult RestoreAsNewDatabase(string newDatabaseName, string backupFile)
        {
            string fullPath = Path.Combine(backupFolder, backupFile);

            bool result = _helper.RestoreDatabaseAs(newDatabaseName, fullPath);

            TempData["msg"] = result
                ? "Database Restored as New Database!"
                : "Restore Failed.";

            return RedirectToAction("Index");
        }

        // ===============================
        // UPLOAD BACKUP FILE (.bak)
        // ===============================
        [HttpPost]
        public async Task<IActionResult> UploadBackup(IFormFile backupFile)
        {
            if (backupFile == null || backupFile.Length == 0)
                return BadRequest("Invalid file");

            if (!Directory.Exists(backupFolder))
                Directory.CreateDirectory(backupFolder);

            string filePath = Path.Combine(backupFolder, backupFile.FileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await backupFile.CopyToAsync(stream);
            }

            TempData["msg"] = "Backup file uploaded successfully.";

            return RedirectToAction("Index");
        }

        // ===============================
        // SCHEDULED BACKUP
        // ===============================
        [HttpPost]
        public IActionResult ScheduledBackup(string databaseName)
        {
            bool result = _helper.BackupDatabase(databaseName, backupFolder);

            return Json(new
            {
                success = result,
                message = result ? "Scheduled backup completed" : "Backup failed"
            });
        }
    }
}