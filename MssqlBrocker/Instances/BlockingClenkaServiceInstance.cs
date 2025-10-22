using Azure;
using Azure.Core;
using Azure.Identity;
using Azure.ResourceManager;
using Azure.ResourceManager.Resources;
using Azure.ResourceManager.Storage;
using Azure.ResourceManager.Storage.Models;
using MssqlBrocker.Models;
using OpenServiceBroker.Instances;

namespace MssqlBrocker.Instances
{
    /// <summary>
    /// To implement service instance provisioning and deprovisioning logic.
    /// Create a class that implements the BlockingClenkaServiceInstance interface.
    /// </summary>
    public class BlockingClenkaServiceInstance : IServiceInstanceBlocking
    {
        // https://learn.microsoft.com/en-us/dotnet/azure/sdk/resource-management?tabs=PowerShell
        private readonly ILogger<BlockingClenkaServiceInstance> _logger;
        private readonly ArmClient _azureResourceGroupClient;
        private readonly IConfiguration _configuration;
        

        //private readonly IAzureStorageProviderClient _azureStorageProviderClient;
        //private readonly IAzureStorageClient _azureStorageClient;
        public BlockingClenkaServiceInstance(ILogger<BlockingClenkaServiceInstance> logger, IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;
            _azureResourceGroupClient = new ArmClient(new DefaultAzureCredential());
        }
        public async Task<ServiceInstanceProvision> ProvisionAsync(ServiceInstanceContext context, ServiceInstanceProvisionRequest request)
        {

            LogContext(_logger, "Provisioning", context);
            LogRequest(_logger, request);

            try
            {
                var orgId = request.OrganizationGuid;
                var spaceId = request.SpaceGuid;
                var tagLine = new TagLine(orgId, spaceId, context.InstanceId);
                var resourceGroupName = $"{tagLine.OrgId}_{tagLine.InstanceId}";
                AzureLocation location = AzureLocation.EastUS;

                // Get the subscription ID from AzureOrgSettings in appsettings.json
                var subscriptionId = _configuration.GetValue<string>("AzureOrgSettings:SubscriptionId");


                // Check if resource group exists else create it
                //var subscription = _azureResourceGroupClient.GetDefaultSubscription();
                var subscription = _azureResourceGroupClient.GetSubscriptionResource(new ResourceIdentifier($"/subscriptions/{subscriptionId}"));

                // Check if resource group exists
                bool exists = await subscription.GetResourceGroups().ExistsAsync(resourceGroupName);
                if (!exists)
                {
                    // Create the resource group
                    var resourceGroupData = new ResourceGroupData(location)
                    {
                        Tags =
                        {
                            { "OrganizationId", tagLine.OrgId },
                            { "SpaceId", tagLine.InstanceId }
                        }
                    };
                
                    await subscription.GetResourceGroups()
                        .CreateOrUpdateAsync(
                            WaitUntil.Completed,
                            resourceGroupName,
                            resourceGroupData
                        );

                    Console.WriteLine($"Resource group '{resourceGroupName}' created.");
                }
                else
                {
                    Console.WriteLine($"Resource group '{resourceGroupName}' already exists.");
                }
                var resourceGroup = await subscription.GetResourceGroups().GetAsync(resourceGroupName);
                var storageAccount = CreateStorageAccount(context, resourceGroup.Value, tagLine);




                _logger.LogInformation($"Provisioned - request: {{ organization_guid = {request.OrganizationGuid}, " +
                                            $"space_guid = {request.SpaceGuid}, " +
                                            $"service_id = {request.ServiceId}, " +
                                            $"plan_id = {request.PlanId}, " +
                                            $"parameters = {request.Parameters}, " +
                                            $"context = {request.Context} }}");

                return new ServiceInstanceProvision();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during deprovisioning");
                throw;
            }
        }

        public async Task DeprovisionAsync(ServiceInstanceContext context, string serviceId, string planId)
        {
            LogContext(_logger, "Deprovisioning", context);
            _logger.LogInformation($"Deprovisioning - context: {{ instance_id = {context.InstanceId}, " +
                                          $"originating_identity = {{ platform = {context.OriginatingIdentity.Platform}, " +
                                                                    $"value = {context.OriginatingIdentity.Value} }} }}");
            try
            {
           
                // Get the subscription ID from AzureOrgSettings in appsettings.json
                var subscriptionId = _configuration.GetValue<string>("AzureOrgSettings:SubscriptionId");


                // Check if resource group exists else create it
                //var subscription = _azureResourceGroupClient.GetDefaultSubscription();
                var subscription = _azureResourceGroupClient.GetSubscriptionResource(new ResourceIdentifier($"/subscriptions/{subscriptionId}"));
                // First retrieve all storage accounts in the subscription because we do not have information here
                // about the resource group of the storage account we wish to delete.

                var tags = new Dictionary<string, string>
                {
                    { "cf_service_instance_id", context.InstanceId }
                };

                await foreach(var storageAccount in subscription.GetStorageAccountsAsync())
                {
                    bool match = tags.All(tag => storageAccount.Data.Tags.TryGetValue(tag.Key, out var value) && value == tag.Value);
                    if (match)
                    {
                        // Delete the storage account
                        Console.WriteLine($"´Deleting Storage account '{storageAccount.Data.Name}'.");
                        await storageAccount.DeleteAsync(WaitUntil.Completed);
                        Console.WriteLine($"Storage account '{storageAccount.Data.Name}' deleted successfully.");
                    }
                }

                _logger.LogInformation($"Deprovisioned: {{ service_id = {serviceId}, planId = {planId} }}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during deprovisioning");
                throw;
            }

        }

        public Task<ServiceInstanceResource> FetchAsync(string instanceId)
        {
            throw new System.NotImplementedException();
        }

        public Task UpdateAsync(ServiceInstanceContext context, ServiceInstanceUpdateRequest request)
        {
            throw new System.NotImplementedException();
        }

        private async Task<StorageAccountResource?> CreateStorageAccount(ServiceInstanceContext context, ResourceGroupResource resourceGroup, TagLine tagLine)
        {
            
            // Storage account creation logic can be implemented here if needed separately.
            // Create a storage account name based on instance ID
            var storageAccountName = context.InstanceId.Replace("-", "").Substring(0, 24);
            // Create storage account parameters
            var storageAccountData = new StorageAccountCreateOrUpdateContent(
                new StorageSku(StorageSkuName.StandardLrs), // Standard Locally Redundant Storage
                StorageKind.StorageV2, // General Purpose v2
                AzureLocation.EastUS)
            {
                Tags =
                    {
                        { "cf_org_id", tagLine.OrgId },
                        { "cf_space_id", tagLine.SpaceId },
                        { "cf_service_instance_id", context.InstanceId }
                    },
                AccessTier = StorageAccountAccessTier.Hot,
                AllowBlobPublicAccess = false,
                MinimumTlsVersion = StorageMinimumTlsVersion.Tls1_2,
                EnableHttpsTrafficOnly = true
            };

            // Check if storage account exists
            bool exists = await resourceGroup.GetStorageAccounts()
                .ExistsAsync(storageAccountName);

            if (!exists)
            {
                // Create the storage account
                var storageAccount = await resourceGroup.GetStorageAccounts()
                    .CreateOrUpdateAsync(
                        WaitUntil.Completed,
                        storageAccountName,
                        storageAccountData
                    );

                Console.WriteLine($"Storage account '{storageAccountName}' created successfully.");
                Console.WriteLine($"Storage account ID: {storageAccount.Value.Id}");
                return storageAccount.Value;
            }
            else
            {
                Console.WriteLine($"Storage account '{storageAccountName}' already exists.");
                return null;
            }
        }

        private static void LogContext(ILogger log, string operation, ServiceInstanceContext context)
        {
            log.LogInformation(
                $"{operation} - context: {{ instance_id = {context.InstanceId}, " +
                                        $"originating_identity = {{ platform = {context.OriginatingIdentity?.Platform}, " +
                                                                  $"value = {context.OriginatingIdentity?.Value} }} }}");
        }

        private static void LogRequest(ILogger log, ServiceInstanceProvisionRequest request)
        {
            log.LogInformation(
                $"Provision - request: {{ organization_guid = {request.OrganizationGuid}, " +
                                        $"space_guid = {request.SpaceGuid}, " +
                                        $"service_id = {request.ServiceId}, " +
                                        $"plan_id = {request.PlanId}, " +
                                        $"parameters = {request.Parameters}, " +
                                        $"context = {request.Context} }}");
        }

    }
    
}
