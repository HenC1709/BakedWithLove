using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Catalog;
using Microsoft.EntityFrameworkCore;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Data.Configurations;

internal static class CatalogConfiguration
{
    public static void Configure(ModelBuilder model)
    {
        var product = model.Entity<Product>();
        product.ToTable("Products", t => t.HasCheckConstraint("CK_Product_Id",
            "Id <> '00000000-0000-0000-0000-000000000000'"));
        product.HasKey(x => x.Id);
        product.Property(x => x.Id).ValueGeneratedNever();

        var slot = model.Entity<Slot>();
        slot.ToTable("Slots", t => t.HasCheckConstraint("CK_Slot_Code", "Code IN ('Morning','Midday','Afternoon')"));
        slot.HasKey(x => x.Code);
        slot.Property(x => x.Code).HasConversion<string>().ValueGeneratedNever();
        slot.HasData(Enum.GetValues<TimeSlot>().Select(s => new Slot(s)));

        var photo = model.Entity<Photo>();
        photo.ToTable("Photos", t =>
        {
            t.HasCheckConstraint("CK_Photo_Size", "Width > 0 AND Height > 0 AND SizeBytes > 0");
            t.HasCheckConstraint("CK_Photo_Storage", "length(trim(StorageKey)) > 0 AND length(trim(Format)) > 0");
            t.HasCheckConstraint("CK_Photo_Validated", "Validated IN (0,1)");
        });
        photo.HasKey(x => x.Id);
        photo.Property(x => x.Id).ValueGeneratedNever();
        photo.HasIndex(x => x.StorageKey).IsUnique();

        var entry = model.Entity<ProductEntryRow>();
        entry.ToTable("ProductEntries", t =>
        {
            t.HasCheckConstraint("CK_Entry_Price", "PriceCop IS NULL OR (typeof(PriceCop) = 'integer' AND PriceCop BETWEEN 0 AND 2147483647)");
            t.HasCheckConstraint("CK_Entry_Position", "typeof(Position) = 'integer' AND Position >= 0");
            t.HasCheckConstraint("CK_Entry_Category", "Category IN ('Breakfast','MorningDesserts','Lunch','AfternoonDesserts','Drinks')");
            t.HasCheckConstraint("CK_Entry_Visibility", "Visibility IN ('Included','Retired')");
            t.HasCheckConstraint("CK_Entry_Initial", "InitialAvailability IN ('Available','SoldOut')");
            t.HasCheckConstraint("CK_Entry_Diet", "Vegetarian IN (0,1) AND Vegan IN (0,1)");
        });
        entry.HasKey(x => new { x.RevisionId, x.ProductId });
        entry.Property(x => x.Category).HasConversion<string>();
        entry.Property(x => x.Visibility).HasConversion<string>();
        entry.Property(x => x.InitialAvailability).HasConversion<string>();
        entry.HasOne<Revision>().WithMany().HasForeignKey(x => x.RevisionId).OnDelete(DeleteBehavior.Cascade);
        entry.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        entry.HasOne<Photo>().WithMany().HasForeignKey(x => x.PhotoId).OnDelete(DeleteBehavior.ClientNoAction);
        entry.HasIndex(x => x.ProductId);
        entry.HasIndex(x => x.PhotoId).HasFilter("PhotoId IS NOT NULL");

        var assignment = model.Entity<ProductSlot>();
        assignment.ToTable("ProductSlots");
        assignment.HasKey(x => new { x.RevisionId, x.ProductId, x.Slot });
        assignment.Property(x => x.Slot).HasConversion<string>();
        assignment.HasOne<ProductEntryRow>().WithMany().HasForeignKey(x => new { x.RevisionId, x.ProductId })
            .OnDelete(DeleteBehavior.Cascade);
        assignment.HasOne<Slot>().WithMany().HasForeignKey(x => x.Slot).OnDelete(DeleteBehavior.Restrict);
        assignment.HasIndex(x => new { x.Slot, x.RevisionId });

        var stock = model.Entity<Stock>();
        stock.ToTable("Availabilities", t =>
        {
            t.HasCheckConstraint("CK_Stock_Status", "Status IN ('Available','SoldOut')");
            t.HasCheckConstraint("CK_Stock_Version", "typeof(StockVersion) = 'integer' AND StockVersion >= 0");
        });
        stock.HasKey(x => x.ProductId);
        stock.Property(x => x.ProductId).ValueGeneratedNever();
        stock.HasOne<Product>().WithOne().HasForeignKey<Stock>(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        stock.Property(x => x.Status).HasConversion<string>();
        stock.Property(x => x.StockVersion).IsConcurrencyToken();
    }
}
