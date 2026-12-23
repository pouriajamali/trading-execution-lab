// Copyright (c) 2026 Pouria Jamali
// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Xml.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

internal static class TestApiBuilder
{
    public static WebApplicationBuilder Create()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        // Match the API host. Test keys live only for this host's lifetime.
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        // The startup key-ring check also needs an in-memory XML store.
        builder.Services.Configure<KeyManagementOptions>(options =>
            options.XmlRepository = new InMemoryXmlRepository());
        return builder;
    }

    private sealed class InMemoryXmlRepository : IXmlRepository
    {
        private readonly ConcurrentQueue<XElement> elements = new();

        public IReadOnlyCollection<XElement> GetAllElements() =>
            elements.Select(element => new XElement(element)).ToArray();

        public void StoreElement(XElement element, string friendlyName) =>
            elements.Enqueue(new XElement(element));
    }
}
