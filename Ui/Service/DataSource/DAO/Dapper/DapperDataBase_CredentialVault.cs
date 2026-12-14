using System;
using System.Collections.Generic;
using System.Linq;
using Dapper;
using _1RM.Model.Protocol.Base;
using NUlid;
using Newtonsoft.Json;

// ReSharper disable InconsistentNaming

namespace _1RM.Service.DataSource.DAO.Dapper
{
    public partial class DapperDatabase
    {
        private void InitPasswordVault()
        {
            lock (this)
            {
                _dbConnection?.Execute(NormalizedSql(@$"
CREATE TABLE IF NOT EXISTS `{TableCredential.TABLE_NAME}` (
    `{nameof(TableCredential.Id)}`       VARCHAR (64) PRIMARY KEY
                                              NOT NULL
                                              UNIQUE,
    `{nameof(TableCredential.Name)}`     VARCHAR (128)
                                              NOT NULL
                                              UNIQUE,
    `{nameof(TableCredential.Hash)}`     VARCHAR (32) NOT NULL,
    `{nameof(TableCredential.Json)}`     TEXT         NOT NULL
);
"));
            }
        }

        public override ResultSelects<Credential> GetCredentials(bool closeInEnd = false)
        {
            string info = IoC.Translate("We can not select from database:");

            lock (this)
            {
                var result = OpenConnection(info);
                if (!result.IsSuccess) return ResultSelects<Credential>.Fail(result.ErrorInfo);
                try
                {
                    var ps = _dbConnection.Query<TableCredential>(NormalizedSql($"SELECT * FROM `{TableCredential.TABLE_NAME}`"))
                                                            .Select(x => x.ToCredential())
                                                            .Where(x => x != null).ToList();
                    return ResultSelects<Credential>.Success((ps as List<Credential>)!);
                }
                catch (Exception e)
                {
                    return ResultSelects<Credential>.Fail(info, DatabaseName, e.Message);
                }
            }
        }

        private string SqlInsertCredentialVault => NormalizedSql($@"INSERT INTO `{TableCredential.TABLE_NAME}`
(`{nameof(TableCredential.Id)}`,`{nameof(TableCredential.Name)}`,`{nameof(TableCredential.Hash)}`, `{nameof(TableCredential.Json)}`)
VALUES
(@{nameof(TableCredential.Id)}, @{nameof(TableCredential.Name)}, @{nameof(TableCredential.Hash)}, @{nameof(TableCredential.Json)});");

        public override Result AddCredential(ref Credential credential)
        {
            string info = IoC.Translate("We can not insert into database:");
            lock (this)
            {
                var result = OpenConnection(info);
                if (!result.IsSuccess) return result;

                try
                {
                    var tableCredential = credential.ToTableCredential();
                    int affCount = _dbConnection?.Execute(SqlInsertCredentialVault, tableCredential) ?? 0;
                    if (affCount > 0)
                    {
                        credential.DatabaseId = tableCredential.Id; // update the DatabaseId to match the new Id
                        SetTableUpdateTimestamp(TableCredential.TABLE_NAME);
                        return Result.Success();
                    }
                    return Result.Fail(info, DatabaseName, "No rows affected during insert operation.");
                }
                catch (Exception e)
                {
                    return Result.Fail(info, DatabaseName, e.Message);
                }
            }
        }

        // Prepare the serialized rows from copies. A rollback must leave the cached
        // objects untouched even if only one of several related rows was missing.
        private Result CommitCredentialChange(string info, List<ProtocolBaseWithAddressPortUserPwd>? related,
            Action<ProtocolBaseWithAddressPortUserPwd> apply, Func<System.Data.IDbTransaction, bool> writeCredential)
        {
            var changes = related?.Select(protocol =>
            {
                var copy = (ProtocolBaseWithAddressPortUserPwd)protocol.Clone();
                copy.SetNotifyPropertyChangedEnabled(false);
                apply(copy);
                return copy.ToTableServer();
            }).ToList();

            using (var transaction = _dbConnection!.BeginTransaction())
            {
                if (!writeCredential(transaction) ||
                    (changes is { Count: > 0 } && _dbConnection.Execute(SqlUpdate, changes, transaction) != changes.Count))
                {
                    transaction.Rollback();
                    return Result.Fail(info, DatabaseName, "Could not update all credential and server rows.");
                }
                transaction.Commit();
            }
            related?.ForEach(apply);
            SetTableUpdateTimestamp(TableCredential.TABLE_NAME);
            if (changes is { Count: > 0 })
                SetTableUpdateTimestamp(TableServer.TABLE_NAME);
            return Result.Success();
        }

        private string SqlUpdatePasswordVault => NormalizedSql($@"UPDATE `{TableCredential.TABLE_NAME}` SET
`{nameof(TableCredential.Name)}` = @{nameof(TableCredential.Name)},
`{nameof(TableCredential.Hash)}` = @{nameof(TableCredential.Hash)},
`{nameof(TableCredential.Json)}` = @{nameof(TableCredential.Json)}
WHERE `{nameof(TableCredential.Id)}`= @{nameof(TableCredential.Id)};");
        public override Result UpdateCredential(Credential credential, List<ProtocolBaseWithAddressPortUserPwd>? relatedProtocols = null)
        {
            string info = IoC.Translate("We can not update on database:");
            lock (this)
            {
                var result = OpenConnection(info);
                if (!result.IsSuccess || _dbConnection == null) return result;
                try
                {
                    var update = credential.CloneMe();
                    update.SetNotifyPropertyChangedEnabled(false);
                    update.Address = "";
                    update.Port = "";
                    var row = new TableCredential
                    {
                        Id = update.DatabaseId,
                        Name = update.Name,
                        Hash = update.GetHash(),
                        Json = JsonConvert.SerializeObject(update),
                    };

                    void Apply(ProtocolBaseWithAddressPortUserPwd protocol)
                    {
                        protocol.InheritedCredentialName = update.Name;
                        protocol.SetCredential(update, true);
                    }

                    return CommitCredentialChange(info, relatedProtocols, Apply,
                        transaction => _dbConnection.Execute(SqlUpdatePasswordVault, row, transaction) == 1);
                }
                catch (Exception e)
                {
                    return Result.Fail(info, DatabaseName, e.Message);
                }
            }
        }

        //public override Result UpdateCredential(IEnumerable<Credential> credentials)
        //{
        //    string info = IoC.Translate("We can not update on database:");
        //    lock (this)
        //    {
        //        var result = OpenConnection(info);
        //        if (!result.IsSuccess) return result;
        //        try
        //        {
        //            var items = new List<TableCredential>();
        //            foreach (var credential in credentials)
        //            {
        //                var tpv = new TableCredential()
        //                {
        //                    Name = credential.Name,
        //                    Hash = credential.GetHash(),
        //                    Json = JsonConvert.SerializeObject(credential),
        //                };
        //                items.Add(tpv);
        //            }
        //            var ret = _dbConnection?.Execute(SqlUpdate, items) > 0;
        //            if (ret)
        //            {
        //                return Result.Success();
        //            }
        //            return Result.Fail(info, DatabaseName, "No rows affected during update operation.");
        //        }
        //        catch (Exception e)
        //        {
        //            return ResultString.Fail(info, DatabaseName, e.Message);
        //        }
        //    }
        //}

        public override Result DeleteCredential(IEnumerable<string> names, List<ProtocolBaseWithAddressPortUserPwd>? relatedProtocols = null)
        {
            var info = IoC.Translate("We can not delete from database:");
            var keys = names.Distinct(StringComparer.Ordinal).ToArray();
            if (keys.Length == 0) return Result.Success();

            lock (this)
            {
                var result = OpenConnection(info);
                if (!result.IsSuccess || _dbConnection == null) return result;
                try
                {
                    var sql = DatabaseType == DatabaseType.PostgreSQL
                        ? $@"DELETE FROM `{TableCredential.TABLE_NAME}` WHERE `{nameof(TableCredential.Name)}` = ANY(@{nameof(TableCredential.Name)});"
                        : $@"DELETE FROM `{TableCredential.TABLE_NAME}` WHERE `{nameof(TableCredential.Name)}` IN @{nameof(TableCredential.Name)};";
                    return CommitCredentialChange(info, relatedProtocols, protocol => protocol.InheritedCredentialName = "",
                        transaction => _dbConnection.Execute(NormalizedSql(sql), new { Name = keys }, transaction) == keys.Length);
                }
                catch (Exception e)
                {
                    return Result.Fail(info, DatabaseName, e.Message);
                }
            }
        }
    }
}
