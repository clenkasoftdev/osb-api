using Newtonsoft.Json.Linq;
using OpenServiceBroker.Catalogs;
using System.Numerics;

namespace MssqlBrocker.Services
{
    /// <summary>
    /// A service broker allows a platform to provision service instances for applications you or someone else writes. 
    /// </summary>
    public class ClenkaCatalogService : ICatalogService
    {
        private const string ServiceId = "7e17396b-a696-4459-af1f-b35b875ee81b";
        private const string BasicPlanId = "fe342717-b157-48f1-b9b2-e3e7b8057170";
        private const string PremiumPlanId = "cf9f1e19-2750-4978-a8c9-8cea4b9a11ab";

        private static readonly Task<Catalog> CatalogTask = Task.FromResult(

            // Define the catalog of services and plans that this service broker offers.
            // A service broker must at least offer one service with one plan.
            // Here, a single service with one plan is defined.
            new Catalog
            {
                Services = 
                {
                    new Service
                    {
                        Id = ServiceId,
                        Name = "clenkasoft",
                        Description = "The magnificent and well-known clenkasoft service",

                        // Since this service broker will not yet have support for binding services to applications,
                        // these properties are set to false.
                        Bindable = false,
                        BindingsRetrievable = false,

                        // This service broker will be used to provision instances so fetching them should also be supported.
                        InstancesRetrievable = true,

                        // No support yet for service plan updates.
                        PlanUpdateable = false,

                        Metadata = ServiceMetadata,

                        Plans = {
                                    new Plan
                                    {
                                        Id = BasicPlanId,
                                        Name = "basic",
                                        Description = "Basic plan",
                                        Free = true,
                                        Metadata = BasicPlanMetadata
                                    }
                                }
                    }
                }
            }
        );

        public Task<Catalog> GetCatalogAsync() => CatalogTask;

    private static readonly JObject ServiceMetadata =
          JObject.FromObject(
              new
              {
                  displayName = "clenkasoft service",
                  longDescription = "The magnificent and well-known clenkasoft  service"
              });

        private static readonly JObject BasicPlanMetadata =
            JObject.FromObject(
                new
                {
                    displayName = "Basic plan"
                });

        private static readonly JObject PremiumPlanMetadata =
            JObject.FromObject(
                new
                {
                    displayName = "Premium plan"
                });
    }
}
