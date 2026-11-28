using Logistics.Domain.Shared;
using Logistics.Web.Attention;
using Logistics.Web.Fleet;
using Logistics.Web.Http;
using Logistics.Web.Inbound;
using Logistics.Web.Orders;
using Logistics.Web.Planning;
using Logistics.Web.Search;
using Logistics.Web.Shipping;
using Logistics.Web.Warehouse;

namespace Logistics.Web;

public static class WebServices
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Ce adaugă web-ul peste logică: adresele paginilor, căutarea aplicației (Ctrl K) și ce e de
        /// rezolvat (bara de sus, panoul principal). Ordinea surselor e ordinea grupurilor.
        /// </summary>
        public IServiceCollection AddWeb()
        {
            services.AddScoped<IUrlGenerator, AppPages>();
            services.AddScoped<ApiUrls>();

            services.AddScoped<ISearchSource, ArrivalSearchSource>();
            services.AddScoped<ISearchSource, StockSearchSource>();
            services.AddScoped<ISearchSource, OrderSearchSource>();
            services.AddScoped<ISearchSource, VehicleSearchSource>();
            services.AddScoped<ISearchSource, ShipmentSearchSource>();
            services.AddScoped<AppSearch>();

            services.AddScoped<IAttentionSource, ArrivalAttention>();
            services.AddScoped<IAttentionSource, StockAttention>();
            services.AddScoped<IAttentionSource, PlanAttention>();
            services.AddScoped<IAttentionSource, ShipmentAttention>();
            services.AddScoped<AttentionCenter>();

            return services;
        }
    }
}
