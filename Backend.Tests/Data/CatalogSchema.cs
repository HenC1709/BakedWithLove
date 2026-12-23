using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace BakedWithLove.Api.Tests.Data;

internal static class CatalogSchema
{
    public const string Initial = "20261215013445_InitialCatalogPersistence";

    public const string Identity = "20261216002831_AddAdministrativeIdentity";
    public const string Sessions = "20261219003742_AddAdministrativeSessions";

    public const string Commercial = "20261221011527_AddCommercialOperations";

    public static IRelationalModel SessionsModel(BakedWithLoveDbContext db)
    {
        var model = new AddAdministrativeSessions().TargetModel;
        return db.GetService<IModelRuntimeInitializer>().Initialize(model, designTime: true).GetRelationalModel();
    }

    public static IRelationalModel IdentityModel(BakedWithLoveDbContext db)
    {
        var model = new AddAdministrativeIdentity().TargetModel;
        return db.GetService<IModelRuntimeInitializer>().Initialize(model, designTime: true).GetRelationalModel();
    }

    public static IRelationalModel InitialModel(BakedWithLoveDbContext db)
    {
        var model = new InitialCatalogPersistence().TargetModel;
        return db.GetService<IModelRuntimeInitializer>().Initialize(model, designTime: true).GetRelationalModel();
    }
}
