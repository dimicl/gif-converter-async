using GIFConverterAsync;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Processing;
using System;
using System.IO;
using System.Net;
using System.Text;
using static System.Net.Mime.MediaTypeNames;

namespace GIFConverterAsync
{
    public class WebServer
    {
        private readonly string _prefix;
        private readonly string _rootDir;
        private HttpListener? _listener;
        private readonly GIFService _gifService;
        private readonly Cache _cache;

        public WebServer(string prefix, string rootDir)
        {
            _prefix = prefix;
            _rootDir = rootDir;
            Directory.CreateDirectory(_rootDir);
            _gifService = new GIFService();
            _cache = new Cache();
        }

        public async Task StartAsync()
        {
            _listener = new HttpListener();
            _listener.Prefixes.Add(_prefix);
            _listener.Start();

            Console.WriteLine($"Server pokrenut na {_prefix}");

            while (_listener.IsListening)
            {
                try
                {
                    Console.WriteLine($"Čekam zahtev u {DateTime.Now}...");
                    var context =  await _listener.GetContextAsync();
                    Console.WriteLine($"Zahtev primljen u {DateTime.Now}");

                    Task task = Task.Run(() => HandleRequestAsync(context));
                }
                catch (HttpListenerException)
                {
                    Console.WriteLine("Server je zaustavljen");
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Greska: " + ex);
                }
            }
        }

        public void Stop()
        {
            _listener?.Stop();
            _listener?.Close();
        }

        private async Task HandleRequestAsync(HttpListenerContext context)
        {
            var request = context.Request;
            var response = context.Response;
            Console.WriteLine($"[{DateTime.Now}] Zahtev na threadu {Thread.CurrentThread.ManagedThreadId}");    

            if (request.HttpMethod != "GET")
            {
                await RespondAsync(response, 405, "Dozvoljen je samo GET");
                return;
            }

            string relativePath = request.Url!.AbsolutePath.TrimStart('/');
            if (string.IsNullOrEmpty(relativePath))
            {
                await RespondAsync(response, 400, "Morate navesti ime fajla");
                return;
            }


            string filePath = Path.Combine(_rootDir, relativePath);

            if (!File.Exists(filePath))
            {
                await RespondAsync(response, 404, "Fajl nije pronadjen");
                return;
            }

            if(_cache.TryGet(filePath, out var cached))
            {
                Console.WriteLine($"[CACHE] {relativePath}");                
                await WriteResponseAsync(response, cached.StatusCode, cached.ContentType, cached.Body);
                return;

            }

            try
            {
                using var ms = new MemoryStream();
                await _gifService.CreateAnimatedGIF(filePath, ms, 10, 50);
                byte[] gifBytes = ms.ToArray();

                _cache.Set(filePath, 200, "image/gif", gifBytes);
                
                await WriteResponseAsync(response, 200, "image/gif", gifBytes);
                Console.WriteLine($"[OK] Procesuirano {relativePath} kao GIF");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Greska: {ex.Message}");
                await RespondAsync(response, 500, "Greska prilikom proceusiranja");
            }            
        }

        private async Task RespondAsync(HttpListenerResponse response, int code, string message)
        {
            byte[] buf = Encoding.UTF8.GetBytes(message ?? "");
            await WriteResponseAsync(response, code, "text/plain; charset=utf-8", buf);
        }

        private async Task WriteResponseAsync(HttpListenerResponse response, int code, string contentType, byte[] body)
        {
            response.StatusCode = code;
            response.ContentType = contentType ?? "text/plain; charset=utf-8";

            if(body != null && body.Length > 0)
            {
                response.ContentLength64 = body.Length;
                await response.OutputStream.WriteAsync(body, 0, body.Length);
            }
            response.OutputStream.Close();

        }


    }
}
