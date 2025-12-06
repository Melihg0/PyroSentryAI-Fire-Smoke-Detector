namespace PyroSentryAI.Services.Configuration
{
    public class AppSettings
    {
        public string? ModelPath { get; set; }
        public bool UseGpu { get; set; } = true;
        public int DefaultAnalysisFps { get; set; } = 2;
        public decimal DefaultConfidenceThreshold { get; set; } = 0.30m;
    }
}
