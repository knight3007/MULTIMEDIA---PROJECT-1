using System;

namespace MP1.Pipeline
{
    [Serializable]
    public sealed class ImportJob
    {
        public int schema = 1;
        public string job_id, container, workbook_path, workbook_name, workbook_sha256, payload_sha256;
        public int item_count;
        public string run_id, service = "", state = "starting";
        public int exit_code, attempts = 1;
        public string last_error, started_utc, finished_utc, active_pack;
    }
}
