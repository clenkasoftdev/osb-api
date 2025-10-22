using Azure;
using Azure.Core;
using Microsoft.AspNetCore.Mvc;
using MssqlBrocker.Instances;
using MssqlBrocker.Services;
using OpenServiceBroker;
using OpenServiceBroker.Catalogs;
using OpenServiceBroker.Errors;
using OpenServiceBroker.Instances;
using System.ComponentModel.DataAnnotations;
using System.Net;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddTransient<ICatalogService, ClenkaCatalogService>();
builder.Services.AddTransient<IServiceInstanceBlocking, BlockingClenkaServiceInstance>();
builder.Services.AddMvc().AddOpenServiceBroker();

var app = builder.Build();


if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();


// Middleware
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Minimal API endpoint replacing the controller action
// Replace the existing /v2/catalog mapping with this version
app.MapGet("/v2/catalog",
    async (HttpContext http, ICatalogService service) =>
    {
        var requestHeaders = http.Request.GetTypedHeaders();
        var responseHeaders = http.Response.GetTypedHeaders();

        string? eTag = (service as IETagProvider)?.ETag;
        if (!string.IsNullOrEmpty(eTag))
        {
            if (requestHeaders.IfNoneMatch?.Any(x => x.Tag.Value == eTag) ?? false)
                return Results.StatusCode((int)HttpStatusCode.NotModified);
            responseHeaders.ETag = new(eTag);
        }

        var lastModified = (service as ILastModifiedProvider)?.LastModified;
        if (lastModified.HasValue)
        {
            if (requestHeaders.IfModifiedSince.HasValue && requestHeaders.IfModifiedSince <= lastModified.Value)
                return Results.StatusCode((int)HttpStatusCode.NotModified);
            responseHeaders.LastModified = lastModified;
        }

        return Results.Ok(await service.GetCatalogAsync());
    });
 

app.Run();

app.Run();

