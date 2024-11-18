using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Server
{
    public class FileTransferConfig
    {
        public string IP { get; set; }
        public int Port { get; set; }
        public string SendFolder { get; set; }
        public string ReceiveFolder { get; set; }
    }
}
