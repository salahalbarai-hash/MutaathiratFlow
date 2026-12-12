using SQLite;
using TamweelFlow.Models;

namespace TamweelFlow.Data;

/// <summary>
/// طبقة الوصول لقاعدة بيانات SQLite المحلية مع التهيئة الآمنة والبيانات الأولية والنسخ الاحتياطي.
/// </summary>
public sealed class AppDatabase
{
    public const string DatabaseFileName = "tamweelflow.db3";

    private readonly string _dbPath;
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private SQLiteAsyncConnection? _connection;

    public AppDatabase()
    {
        _dbPath = Path.Combine(FileSystem.AppDataDirectory, DatabaseFileName);
    }

    public string DatabasePath => _dbPath;

    private async Task<SQLiteAsyncConnection> GetConnectionAsync()
    {
        if (_connection is not null)
        {
            return _connection;
        }

        await _semaphore.WaitAsync();
        try
        {
            if (_connection is null)
            {
                var conn = new SQLiteAsyncConnection(
                    _dbPath,
                    SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.SharedCache);

                await conn.CreateTableAsync<Collector>();
                await conn.CreateTableAsync<Client>();
                await conn.CreateTableAsync<Installment>();

                _connection = conn;
            }

            return _connection;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task InitializeAsync()
    {
        await GetConnectionAsync();
    }

    #region Collectors

    public async Task<List<Collector>> GetAllCollectorsAsync()
    {
        var conn = await GetConnectionAsync();
        return await conn.Table<Collector>()
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.Id)
            .ToListAsync();
    }

    public async Task<List<Collector>> GetActiveCollectorsAsync()
    {
        var conn = await GetConnectionAsync();
        return await conn.Table<Collector>()
            .Where(c => c.IsActive)
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.Id)
            .ToListAsync();
    }

    public async Task<int> SaveCollectorAsync(Collector collector)
    {
        ArgumentNullException.ThrowIfNull(collector);
        collector.Name = collector.Name.Trim();
        if (string.IsNullOrWhiteSpace(collector.Name))
        {
            throw new ArgumentException("اسم المحصّل مطلوب.", nameof(collector));
        }

        var conn = await GetConnectionAsync();
        if (collector.Id == 0)
        {
            if (collector.DisplayOrder <= 0)
            {
                var existing = await GetAllCollectorsAsync();
                collector.DisplayOrder = existing.Count == 0 ? 1 : existing.Max(x => x.DisplayOrder) + 1;
            }
            return await conn.InsertAsync(collector);
        }

        return await conn.UpdateAsync(collector);
    }

    public async Task MoveCollectorOrderAsync(int collectorId, int delta)
    {
        var collectors = await GetAllCollectorsAsync();
        var index = collectors.FindIndex(c => c.Id == collectorId);
        if (index < 0)
        {
            return;
        }

        var targetIndex = index + delta;
        if (targetIndex < 0 || targetIndex >= collectors.Count)
        {
            return;
        }

        (collectors[index], collectors[targetIndex]) = (collectors[targetIndex], collectors[index]);

        var conn = await GetConnectionAsync();
        for (int i = 0; i < collectors.Count; i++)
        {
            collectors[i].DisplayOrder = i + 1;
            await conn.UpdateAsync(collectors[i]);
        }
    }

    public async Task<(bool Deleted, string Message)> DeleteCollectorAsync(int collectorId)
    {
        var conn = await GetConnectionAsync();
        var linkedClients = await conn.Table<Client>().Where(c => c.CollectorId == collectorId).CountAsync();
        if (linkedClients > 0)
        {
            return (false, $"لا يمكن حذف المحصّل لوجود {linkedClients} عميل مرتبط به. يمكنك تعطيله بدلاً من الحذف.");
        }

        var deleted = await conn.DeleteAsync<Collector>(collectorId);
        return deleted > 0
            ? (true, "تم حذف المحصّل بنجاح.")
            : (false, "لم يتم العثور على المحصّل.");
    }

    #endregion

    #region Clients

    public async Task<List<Client>> GetAllClientsAsync()
    {
        var conn = await GetConnectionAsync();
        return await conn.Table<Client>()
            .OrderBy(c => c.FullName)
            .ToListAsync();
    }

    public async Task<Client?> GetClientByIdAsync(int clientId)
    {
        var conn = await GetConnectionAsync();
        return await conn.FindAsync<Client>(clientId);
    }

    public async Task<int> SaveClientAsync(Client client)
    {
        ArgumentNullException.ThrowIfNull(client);
        client.FullName = client.FullName.Trim();
        client.PhoneNumber = string.IsNullOrWhiteSpace(client.PhoneNumber) ? null : client.PhoneNumber.Trim();
        client.Notes = string.IsNullOrWhiteSpace(client.Notes) ? null : client.Notes.Trim();

        if (string.IsNullOrWhiteSpace(client.FullName))
        {
            throw new ArgumentException("اسم العميل مطلوب.", nameof(client));
        }

        var conn = await GetConnectionAsync();
        if (client.Id == 0)
        {
            client.CreatedAt = DateTime.UtcNow;
            await conn.InsertAsync(client);
            return client.Id;
        }

        await conn.UpdateAsync(client);
        return client.Id;
    }

    public async Task DeleteClientWithInstallmentsAsync(int clientId)
    {
        var conn = await GetConnectionAsync();
        await conn.RunInTransactionAsync(tran =>
        {
            tran.Execute("DELETE FROM Installments WHERE ClientId = ?", clientId);
            tran.Execute("DELETE FROM Clients WHERE Id = ?", clientId);
        });
    }

    #endregion

    #region Installments

    public async Task<List<Installment>> GetAllInstallmentsAsync()
    {
        var conn = await GetConnectionAsync();
        return await conn.Table<Installment>()
            .OrderBy(i => i.DueDate)
            .ToListAsync();
    }

    public async Task<List<Installment>> GetInstallmentsForClientAsync(int clientId)
    {
        var conn = await GetConnectionAsync();
        return await conn.Table<Installment>()
            .Where(i => i.ClientId == clientId)
            .OrderBy(i => i.DueDate)
            .ThenBy(i => i.Id)
            .ToListAsync();
    }

    public async Task<List<Installment>> GetUnpaidInstallmentsUpToAsync(DateTime inclusiveEndDate)
    {
        var end = inclusiveEndDate.Date;
        var conn = await GetConnectionAsync();
        return await conn.Table<Installment>()
            .Where(i => !i.IsPaid && i.DueDate <= end)
            .OrderBy(i => i.DueDate)
            .ThenBy(i => i.Id)
            .ToListAsync();
    }

    public async Task SaveInstallmentAsync(Installment installment)
    {
        ArgumentNullException.ThrowIfNull(installment);
        installment.DueDate = installment.DueDate.Date;
        installment.FinancingLabel = string.IsNullOrWhiteSpace(installment.FinancingLabel)
            ? null
            : installment.FinancingLabel.Trim();

        if (installment.IsPaid && !installment.PaidDate.HasValue)
        {
            installment.PaidDate = DateTime.Today;
        }
        else if (!installment.IsPaid)
        {
            installment.PaidDate = null;
        }

        var conn = await GetConnectionAsync();
        if (installment.Id == 0)
        {
            await conn.InsertAsync(installment);
        }
        else
        {
            await conn.UpdateAsync(installment);
        }
    }

    public async Task InsertInstallmentsAsync(IEnumerable<Installment> installments)
    {
        var list = installments.Select(i =>
        {
            i.DueDate = i.DueDate.Date;
            i.FinancingLabel = string.IsNullOrWhiteSpace(i.FinancingLabel) ? null : i.FinancingLabel.Trim();
            return i;
        }).ToList();

        if (list.Count == 0)
        {
            return;
        }

        var conn = await GetConnectionAsync();
        await conn.InsertAllAsync(list, runInTransaction: true);
    }

    public async Task MarkInstallmentsPaidAsync(IEnumerable<int> installmentIds, DateTime? paidDate = null)
    {
        var ids = installmentIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return;
        }

        var paidOn = (paidDate ?? DateTime.Today).Date;
        var conn = await GetConnectionAsync();
        await conn.RunInTransactionAsync(tran =>
        {
            foreach (var id in ids)
            {
                var item = tran.Find<Installment>(id);
                if (item is not null && !item.IsPaid)
                {
                    item.IsPaid = true;
                    item.PaidDate = paidOn;
                    tran.Update(item);
                }
            }
        });
    }

    public async Task ToggleInstallmentPaidAsync(int installmentId)
    {
        var conn = await GetConnectionAsync();
        var item = await conn.FindAsync<Installment>(installmentId);
        if (item is null)
        {
            return;
        }

        item.IsPaid = !item.IsPaid;
        item.PaidDate = item.IsPaid ? DateTime.Today : null;
        await conn.UpdateAsync(item);
    }

    public async Task DeleteInstallmentAsync(int installmentId)
    {
        var conn = await GetConnectionAsync();
        await conn.DeleteAsync<Installment>(installmentId);
    }

    #endregion

    #region Backup & Restore

    public async Task<string> ExportDatabaseCopyAsync()
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_connection is not null)
            {
                await _connection.CloseAsync();
                _connection = null;
            }

            if (!File.Exists(_dbPath))
            {
                throw new FileNotFoundException("ملف قاعدة البيانات غير موجود.", _dbPath);
            }

            var exportFileName = $"Mutaathirat_Backup_{DateTime.Now:yyyyMMdd_HHmmss}.db3";
            var exportPath = Path.Combine(FileSystem.CacheDirectory, exportFileName);
            File.Copy(_dbPath, exportPath, overwrite: true);
            return exportPath;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task RestoreDatabaseFromFileAsync(string sourceFilePath)
    {
        if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
        {
            throw new FileNotFoundException("الملف المختار غير موجود.");
        }

        var tempValidationCopy = Path.Combine(FileSystem.CacheDirectory, $"validate_{Guid.NewGuid():N}.db3");
        File.Copy(sourceFilePath, tempValidationCopy, overwrite: true);

        try
        {
            // التحقق من سلامة الجداول قبل استبدال قاعدة البيانات الفعلية
            var validationConn = new SQLiteAsyncConnection(tempValidationCopy, SQLiteOpenFlags.ReadOnly);
            try
            {
                var tableCount = await validationConn.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('Collectors','Clients','Installments')");
                if (tableCount < 3)
                {
                    throw new InvalidDataException("الملف المختار ليس نسخة احتياطية صالحة لتطبيق إدارة المتعثرات.");
                }
            }
            finally
            {
                await validationConn.CloseAsync();
            }

            await _semaphore.WaitAsync();
            try
            {
                if (_connection is not null)
                {
                    await _connection.CloseAsync();
                    _connection = null;
                }

                File.Copy(tempValidationCopy, _dbPath, overwrite: true);
                DeleteSidecarFileIfExists(_dbPath + "-wal");
                DeleteSidecarFileIfExists(_dbPath + "-shm");
            }
            finally
            {
                _semaphore.Release();
            }

            await GetConnectionAsync();
        }
        finally
        {
            DeleteSidecarFileIfExists(tempValidationCopy);
        }
    }

    private static void DeleteSidecarFileIfExists(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // تجاهل أي خطأ في حذف الملفات المؤقتة
        }
    }

    #endregion
}
