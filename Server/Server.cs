
using System.IO;
using System.Net.Sockets;
using System.Net;
using System.Windows;

namespace Server
{
    public class Server
    {
        public void StartServer(FileTransferConfig config)
        {
            TcpListener server = new TcpListener(IPAddress.Parse(config.IP), config.Port);
            server.Start();

            Thread serverThread = new Thread(() =>
            {
                while (true)
                {
                    TcpClient client = server.AcceptTcpClient();
                    Thread clientThread = new Thread(() =>
                    {
                        using (NetworkStream stream = client.GetStream())
                        using (FileStream fs = new FileStream(Path.Combine(config.ReceiveFolder, Guid.NewGuid() + ".file"), FileMode.Create))
                        {
                            stream.CopyTo(fs);
                        }
                        client.Close();
                    });
                    clientThread.Start();
                }
            });
            serverThread.IsBackground = true; // Permite que el thread se detenga al cerrar la app.
            serverThread.Start();
        }
        public void SendFile(FileTransferConfig config, string targetIP, int targetPort, string filePath)
        {
            Thread sendThread = new Thread(() =>
            {
                using (TcpClient client = new TcpClient())
                {
                    client.Connect(targetIP, targetPort);
                    using (NetworkStream stream = client.GetStream())
                    using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read))
                    {
                        fs.CopyTo(stream);
                    }
                }
            });
            sendThread.Start();
        }
        public void SynchronizeAndTransferFiles(FileTransferConfig config, List<FileTransferConfig> targets)
        {
            // Sincronización a la hora pactada
            DateTime targetTime = new DateTime(2024, 11, 17, 10, 0, 0); // Hora de inicio
            while (DateTime.Now < targetTime) Thread.Sleep(1000);

            // Inicia el servidor en un hilo
            Thread serverThread = new Thread(() => StartServer(config));
            serverThread.IsBackground = true;
            serverThread.Start();

            // Obtén archivos a enviar
            string[] files = Directory.GetFiles(config.SendFolder);

            // Envía archivos a cada destino
            foreach (var target in targets)
            {
                foreach (string file in files)
                {
                    SendFile(config, target.IP, target.Port, file);
                }
            }
        }
        private void StartTransferButton_Click(object sender, RoutedEventArgs e)
        {
            FileTransferConfig myConfig = new FileTransferConfig
            {
                IP = "192.168.0.2",
                Port = 8001,
                SendFolder = "C:\\Send",
                ReceiveFolder = "C:\\Receive"
            };

            List<FileTransferConfig> targets = new List<FileTransferConfig>
            {
                new FileTransferConfig { IP = "192.168.0.3", Port = 8002 },
                new FileTransferConfig { IP = "192.168.0.4", Port = 8003 },
                new FileTransferConfig { IP = "192.168.0.5", Port = 8004 }
            };

            SynchronizeAndTransferFiles(myConfig, targets);
        }
    }

}
