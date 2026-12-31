using System.Drawing;
using System.Threading.Channels;

namespace CamCapture.core;

public class CaptureQueue
{
    public record Data
    {
        public Bitmap bmp;
        public string captureName;

        public Data(Bitmap bmp, string captureName)
        {
            this.bmp = bmp;
            this.captureName = captureName;
        }
    }

    public record QRResult
    {
        public string code;
        public string timestamp;

        public QRResult(string code, string timestamp)
        {
            this.code = code;
            this.timestamp = timestamp;
        }
    }
    
    private Channel<Data>  queue = Channel.CreateUnbounded<Data>(new  UnboundedChannelOptions { SingleReader = true });
    private Task worker;
    

    public CaptureQueue()
    {
        worker = Task.Run(store);
    }

    public void Add(Data data)
    {
        queue.Writer.TryWrite(data);
        Console.WriteLine($"Added {data.captureName}");
    }

    private async Task store(Data data)
    {
#pragma warning disable 8604
        data.bmp.Save(data.captureName);
#pragma warning restore
        data.bmp.Dispose();
        Console.WriteLine($"Stored {data.captureName}");
    }

    private async void store()
    {
        while (await queue.Reader.WaitToReadAsync().ConfigureAwait(false))
        {
            while (queue.Reader.TryRead(out Data data))
            {
                try
                {
                    await store(data);
                }
                catch (Exception e)
                {
                    
                }
            }
            
        }
    }

    public async ValueTask Close()
    {
        queue.Writer.TryComplete();
        await worker.ConfigureAwait(false);
    }
    
    
}