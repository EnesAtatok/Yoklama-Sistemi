using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace Yoklama.Kamera.Tests
{
    /// <summary>Kameranın isteklerini kaydeden ve testin verdiği yanıtı dönen küçük yerel sunucu.</summary>
    public sealed class SahteSunucu : IDisposable
    {
        private readonly HttpListener _dinleyici;
        private readonly Func<string, (int kod, string govde)> _yanitla;

        /// <summary>Gelen istekler, ör. "POST /api/yoklama".</summary>
        public List<string> Istekler { get; } = new List<string>();
        public string Adres { get; }

        public SahteSunucu(Func<string, (int kod, string govde)> yanitla)
        {
            _yanitla = yanitla;
            var bos = new TcpListener(IPAddress.Loopback, 0);
            bos.Start();
            Adres = "http://localhost:" + ((IPEndPoint)bos.LocalEndpoint).Port;
            bos.Stop();
            _dinleyici = new HttpListener();
            _dinleyici.Prefixes.Add(Adres + "/");
            _dinleyici.Start();
            _ = DinleAsync();
        }

        private async Task DinleAsync()
        {
            while (true)
            {
                HttpListenerContext ctx;
                try { ctx = await _dinleyici.GetContextAsync(); }
                catch (Exception e) when (e is HttpListenerException || e is ObjectDisposedException) { return; }

                string istek = ctx.Request.HttpMethod + " " + ctx.Request.Url.AbsolutePath;
                lock (Istekler) Istekler.Add(istek);
                var (kod, govde) = _yanitla(istek);
                ctx.Response.StatusCode = kod;
                if (govde != null)
                {
                    byte[] veri = Encoding.UTF8.GetBytes(govde);
                    ctx.Response.ContentType = "application/json";
                    await ctx.Response.OutputStream.WriteAsync(veri, 0, veri.Length);
                }
                ctx.Response.Close();
            }
        }

        public void Dispose() => _dinleyici.Close();
    }
}
