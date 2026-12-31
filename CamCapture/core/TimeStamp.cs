namespace CamCapture.core;

public class TimeStamp
{
    private string tlast;
    private int n;
    private const string DATE_FORMAT = "yyyyMMddHHmmss";
    
    public TimeStamp()
    {
        n = 0;
        tlast = null;
    }

    public string Now()
    {
        string ts = DateTime.Now.ToString(DATE_FORMAT);
        if (ts == tlast) n++;
        else n = 0;
        tlast = ts;
        return $"{ts}_{n}";
    }
}