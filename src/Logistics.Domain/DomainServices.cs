using Logistics.Domain.Containers;
using Logistics.Domain.History;
using Logistics.Domain.Inbound;
using Logistics.Domain.Labels;
using Logistics.Domain.Loading;
using Logistics.Domain.LoadPlans;
using Logistics.Domain.Planning;
using Logistics.Domain.Planning.Dashboard;
using Logistics.Domain.Settings;
using Logistics.Domain.Shipping;
using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Counts;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Domain.Warehouse.Products;
using Logistics.Domain.Warehouse.Rotation;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Domain;

public static class DomainServices
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Serviciile logicii. Ce folosesc ele din afară (repository-urile, interogările,
        /// integrările, unitatea de lucru) vine din <c>AddInfrastructure</c>.
        /// </summary>
        public IServiceCollection AddDomain()
        {
            services.AddScoped<SettingsStore>();
            services.AddSingleton<SettingsValidator>();
            services.AddScoped<HistoryLog>();

            services.AddSingleton(InboundRules.Defaults);
            services.AddScoped<InboundService>();

            services.AddScoped<RotationPolicy>(); // regula de rotație a stocului a fiecărui produs (FEFO, FIFO …)
            services.AddScoped<WarehouseService>();
            services.AddScoped<PickingService>();
            services.AddScoped<LocationLabels>();
            services.AddScoped<StockCountService>(); // inventarul: rafturile blocate cât se numără
            services.AddScoped<ProductService>(); // fișele produselor, pentru capacitatea locațiilor
            services.AddScoped<IReceiptObserver, StockOnReceipt>(); // la recepție: marfa bună intră în stoc
            services.AddSingleton<LayoutValidator>();
            services.AddScoped<LayoutService>(); // configurația depozitului: din ea, locațiile de raft
            services.AddScoped<IDocks, LayoutDocks>(); // și rampele de la Sosiri

            // planul se calculează o dată pe cerere; cine află de confirmare: IPlanObserver
            services.AddScoped<PlanService>();
            services.AddScoped<TransportLookup>();
            services.AddSingleton<DashboardLayoutValidator>();
            services.AddScoped<DashboardLayouts>();

            services.AddScoped<LabelCorrections>();
            services.AddScoped<LabelFactory>();
            services.AddScoped<ParcelLabels>();
            services.AddScoped<ParcelList>();

            services.AddScoped<ShippingService>();
            services.AddScoped<IPlanObserver, ShipmentsOnConfirm>(); // la confirmarea planului: expedierile
            services.AddScoped<ShipmentTracker>();

            services.AddScoped<LoadingService>();

            // containerele maritime: sursele (IContainerSource) vin din AddInfrastructure
            services.AddScoped<ContainerSources>();
            services.AddScoped<ContainerService>();

            services.AddScoped<LoadPlanService>();

            return services;
        }
    }
}
