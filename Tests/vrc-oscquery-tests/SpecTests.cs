using System.Net;
using System.Net.Sockets;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace VRC.OSCQuery.Tests
{
    [TestFixture]
    public class SpecTests
    {
         [Test]
        public void OSCQueryServiceFluent_FromFluentBuilderWithTcpPort_ReturnsSamePort()
        {
            int port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .Build();
            
            Assert.That(port, Is.EqualTo(service.TcpPort));
            
            service.Dispose();
        }
        
        [Test]
        public async Task OSCQueryServiceFluent_OnRandomPort_ReturnsStatusCodeAtRoot()
        {
            int port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();
            
            var result = await new HttpClient().GetAsync($"http://localhost:{port}");
            Assert.True(result.IsSuccessStatusCode);
            
            service.Dispose();
        }
        
        [Test]
        public async Task OSCQueryServiceFluent_WithRandomOSCPort_ReturnsPortInHostInfo()
        {
            int port = Extensions.GetAvailableTcpPort();
            int oscPort = Extensions.GetAvailableUdpPort();
            
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .WithUdpPort(oscPort)
                .StartHttpServer()
                .Build();
            
            // Get HostInfo via HTTP
            var hostInfo = await Extensions.GetHostInfo(IPAddress.Loopback, port);
            Assert.That(hostInfo.oscPort, Is.EqualTo(oscPort));

            service.Dispose();
        }
        
        [Test]
        public async Task OSCQueryServiceFluent_WithAddedIntProperty_ReturnsValueForThatProperty()
        {
            int port = Extensions.GetAvailableTcpPort();

            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();

            int randomInt = new Random().Next();
            
            string name = Guid.NewGuid().ToString();
            string path = $"/{name}";
            service.AddEndpoint<int>(
                path, 
                Attributes.AccessValues.ReadOnly,
                new object[]{randomInt}
            );
            var response = await new HttpClient().GetAsync($"http://localhost:{port}{path}");

            var responseString = await response.Content.ReadAsStringAsync();
            var responseObject = JObject.Parse(responseString);
            
            Assert.That(responseObject[Attributes.VALUE][0]!.Value<int>(), Is.EqualTo(randomInt));
            
            service.Dispose();
        }
        
        [Test]
        public async Task OSCQueryServiceFluent_WithAddedBoolProperty_ReturnsValueForThatProperty()
        {
            var random = new Random();
            int port = Extensions.GetAvailableTcpPort();

            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();

            string name = Guid.NewGuid().ToString();
            string path = $"/{name}";
            service.AddEndpoint<int>(
                path, 
                Attributes.AccessValues.ReadOnly,
                new object[]{false}
            );
            service.SetValue(path, "true");
            
            var response = await new HttpClient().GetAsync($"http://localhost:{port}{path}");

            var responseString = await response.Content.ReadAsStringAsync();
            var responseObject = JObject.Parse(responseString);
            
            Assert.That(responseObject[Attributes.VALUE][0]!.Value<bool>(), Is.EqualTo(true));
            
            service.Dispose();
        }
        
        [Test]
        public async Task OSCQueryServiceFluent_WithMultiplePaths_ReturnsValuesForAllChildren()
        {
            var r = new Random();
            int port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();
            
            int randomInt1 = r.Next();
            int randomInt2 = r.Next();
            
            string name1 = Guid.NewGuid().ToString();
            string name2 = Guid.NewGuid().ToString();
            
            string path1 = $"/{name1}";
            string path2 = $"/{name2}";
            
            service.AddEndpoint<int>(
                path1, 
                Attributes.AccessValues.ReadOnly, 
                 new object[]{randomInt1}
            );

            service.AddEndpoint<int>(
                path2, 
                Attributes.AccessValues.ReadOnly,
                new object[]{randomInt2}
            );
            
            var response = await new HttpClient().GetAsync($"http://localhost:{port}/");

            Assert.True(response.IsSuccessStatusCode);
            
            var responseString = await response.Content.ReadAsStringAsync();
            var responseObject = JsonConvert.DeserializeObject<OSCQueryNode>(responseString);
            
            Assert.That(responseObject.Contents[name1].Value[0], Is.EqualTo(randomInt1));
            Assert.That(responseObject.Contents[name2].Value[0], Is.EqualTo(randomInt2));
            
            service.Dispose();
        }
        
        [Test]
        public void OSCQueryServiceFluent_GetOSCTree_ReturnsExpectedValues()
        {
            var r = new Random();
            int tcpPort = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(tcpPort)
                .StartHttpServer()
                .Build();
            
            int randomInt1 = r.Next();
            int randomInt2 = r.Next();
            
            string name1 = Guid.NewGuid().ToString();
            string name2 = Guid.NewGuid().ToString();
            
            string path1 = $"/{name1}";
            string path2 = $"/{name2}";
            
            service.AddEndpoint<int>(
                path1, 
                Attributes.AccessValues.ReadOnly, 
                new object[]{randomInt1}
            );

            service.AddEndpoint<int>(
                path2, 
                Attributes.AccessValues.ReadOnly,
                new object[]{randomInt2}
            );

            var tree = Task.Run(() => Extensions.GetOSCTree(IPAddress.Loopback, tcpPort)).GetAwaiter().GetResult();
            Assert.NotNull(tree);

            var node1 = tree.GetNodeWithPath(path1);
            var node2 = tree.GetNodeWithPath(path2);
            
            Assert.That(node1.Name, Is.EqualTo(name1));
            Assert.That(node1.Value[0], Is.EqualTo(randomInt1));
            
            Assert.That(node2.Name, Is.EqualTo(name2));
            Assert.That(node2.Value[0], Is.EqualTo(randomInt2));
            
            service.Dispose();
        }
        
        [Test]
        public async Task OSCQueryServiceFluent_AfterAddingGrandChildNode_HasNodesForEachAncestor()
        {

            var port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();

            string fullPath = "/foo/bar/baz";

            service.AddEndpoint<int>(fullPath, Attributes.AccessValues.ReadOnly);
            
            var response = await new HttpClient().GetAsync($"http://localhost:{port}/");

            Assert.True(response.IsSuccessStatusCode);
            
            var responseString = await response.Content.ReadAsStringAsync();
            var result = JsonConvert.DeserializeObject<OSCQueryNode>(responseString);
            
            Assert.NotNull(result.Contents["foo"].Contents["bar"].Contents["baz"]);
        }
        
        [Test]
        public async Task OSCQueryServiceFluent_WithRequestForFavicon_ReturnsSuccess()
        {
            var port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();
            
            var response = await new HttpClient().GetAsync($"http://localhost:{port}/favicon.ico");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }
        
        [Test]
        public async Task OSCQueryServiceFluent_After404_CanReturnParameterValue()
        {
            var port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();
            
            var response = await new HttpClient().GetAsync($"http://localhost:{port}/whatever");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            
            // Add random int param
            string name = Guid.NewGuid().ToString();
            string path = $"/{name}";
            int value = new Random().Next();
            service.AddEndpoint<int>(
                path, 
                Attributes.AccessValues.ReadOnly,
                new object[]{value}
            );

            var tokenSource = new CancellationTokenSource();
            tokenSource.CancelAfter(TimeSpan.FromSeconds(5));
            response = await new HttpClient().GetAsync($"http://localhost:{port}{path}", tokenSource.Token);
            var responseString = await response.Content.ReadAsStringAsync();
            var responseObject = JObject.Parse(responseString);
            
            Assert.That(responseObject[Attributes.VALUE][0]!.Value<int>(), Is.EqualTo(value));
            
            service.Dispose();
        }
        
        [Test]
        public void OSCQueryServiceFluent_GivenInvalidPathToAdd_ReturnsFalse()
        {
            var port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();
            var result = service.AddEndpoint<bool>("invalid", Attributes.AccessValues.ReadWrite);
            Assert.False(result);
        }
        
        [Test]
        public void OSCQueryServiceFluent_RootNode_HasFullPathWithSlash()
        {
            var port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();
            
            var tree = Task.Run(() => Extensions.GetOSCTree(IPAddress.Loopback, port)).GetAwaiter().GetResult();
            Assert.NotNull(tree);
            string rootPath = "/";
            var rootNode = tree.GetNodeWithPath(rootPath);
            Assert.That(rootPath, Is.EqualTo(rootNode.FullPath));
        }
        
        [Test]
        public async Task OSCQueryServiceFluent_WithHostIPAny_ServesOverLoopback()
        {
            int port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithHostIP(IPAddress.Any)
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();

            // Binding to 0.0.0.0 should listen on all interfaces, so a loopback request succeeds.
            var result = await new HttpClient().GetAsync($"http://localhost:{port}");
            Assert.True(result.IsSuccessStatusCode);

            service.Dispose();
        }

        [Test]
        [Category("RequiresNetwork")]
        public async Task OSCQueryServiceFluent_WithHostIPAny_ReachableViaLanIP()
        {
            int port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithHostIP(IPAddress.Any)
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();

            // Connect via the machine's routable LAN IP, not loopback. This is the path a remote
            // device uses, and the one HttpListener refused without a URL ACL on Windows.
            // Requires an active non-loopback adapter, so it is excluded from offline CI runs.
            var lanIp = service.LocalIp;
            var result = await new HttpClient().GetAsync($"http://{lanIp}:{port}?{Attributes.HOST_INFO}");

            Assert.True(result.IsSuccessStatusCode);

            service.Dispose();
        }

        [Test]
        public async Task OSCQueryServiceFluent_WithOscIP_ReturnsOscIPInHostInfo()
        {
            int port = Extensions.GetAvailableTcpPort();
            var oscIp = IPAddress.Parse("192.168.1.50");
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .WithOscIP(oscIp)
                .StartHttpServer()
                .Build();

            var hostInfo = await Extensions.GetHostInfo(IPAddress.Loopback, port);
            Assert.That(hostInfo.oscIP, Is.EqualTo(oscIp.ToString()));

            service.Dispose();
        }

        [Test]
        public void OSCQueryServiceFluent_WithHostIPAny_DoesNotReportUnroutableOscIP()
        {
            var service = new OSCQueryServiceBuilder()
                .WithHostIP(IPAddress.Any)
                .Build();

            Assert.That(service.HostInfo.oscIP, Is.Not.EqualTo(IPAddress.Any.ToString()));

            service.Dispose();
        }

        [TestCase("localhost")]
        [TestCase("localhost:8060")]
        [TestCase("127.0.0.1:8060")]
        [TestCase("192.168.1.50")]
        [TestCase("[::1]:8060")]
        [TestCase("oscquery-test.local:8060")]
        public async Task OSCQueryServiceFluent_WithAllowedHostHeader_Returns200(string host)
        {
            int port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();

            Assert.That(await GetStatusCodeWithHostHeader(port, host), Is.EqualTo(200));

            service.Dispose();
        }

        [Test]
        public async Task OSCQueryServiceFluent_WithMachineNameHostHeader_Returns200()
        {
            int port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();

            Assert.That(await GetStatusCodeWithHostHeader(port, Dns.GetHostName()), Is.EqualTo(200));

            service.Dispose();
        }

        [Test]
        public async Task OSCQueryServiceFluent_WithoutHostHeader_Returns200()
        {
            int port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();

            Assert.That(await GetStatusCodeWithHostHeader(port, null), Is.EqualTo(200));

            service.Dispose();
        }

        [TestCase("evil.example.com")]
        [TestCase("evil.example.com:8060")]
        [TestCase("127.0.0.1.nip.io")]
        [TestCase("evil.example.com@127.0.0.1")]
        [TestCase("127.0.0.1/evil.example.com")]
        public async Task OSCQueryServiceFluent_WithPublicDnsHostHeader_Returns400(string host)
        {
            int port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();

            Assert.That(await GetStatusCodeWithHostHeader(port, host), Is.EqualTo(400));

            service.Dispose();
        }

        [Test]
        public async Task OSCQueryServiceFluent_WithIdleConnection_ClosesConnection()
        {
            int port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();

            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, port);
            using var stream = client.GetStream();

            // Send nothing; the server should give up and close rather than hold the socket open.
            var read = stream.ReadAsync(new byte[1], 0, 1);
            var finished = await Task.WhenAny(read, Task.Delay(TimeSpan.FromSeconds(15)));

            Assert.That(finished, Is.SameAs(read), "Server kept an idle connection open");
            Assert.That(await read, Is.EqualTo(0));

            service.Dispose();
        }

        [TestCase("GARBAGE\r\n\r\n")]
        [TestCase("GET http://[bad HTTP/1.1\r\n\r\n")]
        [TestCase("GET ftp://localhost/ HTTP/1.1\r\n\r\n")]
        public async Task OSCQueryServiceFluent_WithMalformedRequest_Returns400(string request)
        {
            int port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();

            Assert.That(await GetStatusCodeForRawRequest(port, request), Is.EqualTo(400));

            service.Dispose();
        }

        [Test]
        public async Task OSCQueryServiceFluent_WithAbsoluteFormRequest_Returns200()
        {
            int port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();

            var request = $"GET http://localhost:{port}/ HTTP/1.1\r\nHost: localhost:{port}\r\n\r\n";
            Assert.That(await GetStatusCodeForRawRequest(port, request), Is.EqualTo(200));

            service.Dispose();
        }

        [Test]
        public async Task OSCQueryServiceFluent_WithDoubleSlashPath_DoesNotTreatPathAsHost()
        {
            int port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();

            // Resolving "//elsewhere/" against a base URI would make "elsewhere" the host and "/"
            // the path, serving the root node instead of reporting the path as missing.
            var request = "GET //elsewhere/ HTTP/1.1\r\nHost: localhost\r\n\r\n";
            Assert.That(await GetStatusCodeForRawRequest(port, request), Is.EqualTo(404));

            service.Dispose();
        }

        [Test]
        public async Task OSCQueryServiceFluent_WithThrowingMiddleware_Returns500()
        {
            int port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .WithMiddleware((context, next) => throw new InvalidOperationException("middleware failure"))
                .Build();

            var response = await new HttpClient().GetAsync($"http://localhost:{port}/");
            Assert.That((int)response.StatusCode, Is.EqualTo(500));

            service.Dispose();
        }

        [Test]
        public async Task OSCQueryServiceFluent_WithMiddleware_ServesCustomResponse()
        {
            int port = Extensions.GetAvailableTcpPort();
            const string body = "custom middleware response";
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .WithMiddleware(async (context, next) =>
                {
                    if (context.Request.Url.LocalPath != "/custom")
                    {
                        next();
                        return;
                    }

                    context.Response.ContentType = "text/plain";
                    using (var writer = new StreamWriter(context.Response.OutputStream))
                    {
                        await writer.WriteAsync(body);
                    }
                })
                .Build();

            var response = await new HttpClient().GetAsync($"http://localhost:{port}/custom");

            Assert.True(response.IsSuccessStatusCode);
            Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/plain"));
            Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo(body));

            service.Dispose();
        }

        [Test]
        public async Task OSCQueryServiceFluent_WithMiddlewareCallingNext_FallsThroughToRootNode()
        {
            int port = Extensions.GetAvailableTcpPort();
            var middlewareRan = false;
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .WithMiddleware((context, next) =>
                {
                    middlewareRan = true;
                    next();
                    return Task.CompletedTask;
                })
                .Build();

            var response = await new HttpClient().GetAsync($"http://localhost:{port}/");
            var root = JsonConvert.DeserializeObject<OSCQueryNode>(await response.Content.ReadAsStringAsync());

            Assert.True(middlewareRan);
            Assert.True(response.IsSuccessStatusCode);
            Assert.That(root!.FullPath, Is.EqualTo("/"));

            service.Dispose();
        }

        [Test]
        public async Task OSCQueryServiceFluent_WithNonAsciiDescription_ReturnsCompleteBody()
        {
            int port = Extensions.GetAvailableTcpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .StartHttpServer()
                .Build();

            // Multi-byte UTF-8 characters make the byte count exceed the string length, which is
            // what a Content-Length computed from string.Length got wrong.
            const string description = "Lautstärke ✓ 音量 🎚";
            string path = $"/{Guid.NewGuid()}";
            service.AddEndpoint<int>(path, Attributes.AccessValues.ReadOnly, new object[] { 1 }, description);

            var response = await new HttpClient().GetAsync($"http://localhost:{port}{path}");
            var bytes = await response.Content.ReadAsByteArrayAsync();
            var node = JObject.Parse(Encoding.UTF8.GetString(bytes));

            Assert.That(response.Content.Headers.ContentLength, Is.EqualTo(bytes.Length));
            Assert.That(node[Attributes.DESCRIPTION]!.Value<string>(), Is.EqualTo(description));

            service.Dispose();
        }

        /// <summary>
        /// Sends a raw GET so the Host header can be set to values HttpClient refuses to send.
        /// Passing null omits the header, as an HTTP/1.0 client may.
        /// </summary>
        private static Task<int> GetStatusCodeWithHostHeader(int port, string? host)
        {
            var request = host == null
                ? "GET / HTTP/1.0\r\n\r\n"
                : $"GET / HTTP/1.1\r\nHost: {host}\r\n\r\n";
            return GetStatusCodeForRawRequest(port, request);
        }

        private static async Task<int> GetStatusCodeForRawRequest(int port, string request)
        {
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, port);
            using var stream = client.GetStream();

            var requestBytes = Encoding.ASCII.GetBytes(request);
            await stream.WriteAsync(requestBytes);

            using var reader = new StreamReader(stream, Encoding.ASCII);
            var statusLine = await reader.ReadLineAsync();
            return int.Parse(statusLine!.Split(' ')[1]);
        }

        [Test]
        public void OSCQueryServiceFluent_WithUdpPort_ReturnsSamePort()
        {
            var port = Extensions.GetAvailableTcpPort();
            var oscPort = Extensions.GetAvailableUdpPort();
            var service = new OSCQueryServiceBuilder()
                .WithTcpPort(port)
                .WithUdpPort(oscPort)
                .StartHttpServer()
                .Build();
            
            Assert.That(oscPort, Is.EqualTo(service.OscPort));
        }

    }
}