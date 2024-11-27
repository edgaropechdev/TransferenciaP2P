using Server;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Collections;
using System.Windows.Threading;
using System.Timers;

// 27VB Equipo:
// Edgar Osvaldo Pech García
// Nancy Isabella Sanchez Rodriguez
// Janny Lizbeth Rubio Antonio
// Fernando Pineda Canseco
// Yendi Lynelle Rivera Molina

namespace TransferenciaP2P
{
    ///
    /// <summary>
    /// Lógica de interacción para MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private Dictionary<string, string> ips = new Dictionary<string, string>();
        private Dictionary<string, UIElement> uiComponents;
        private int DEFAULT_PORT = 8001;
        private DateTime _targetTime;
        private DispatcherTimer _timer;
        private TimeSpan _remainingTime;
        private List<FileTransferConfig> targets;
        private FileTransferConfig myConfig;
        public MainWindow()
        {
            InitializeComponent();

            string basePath = GetRepositoryRootPath(); // Al iniciar la aplicación se guarda en variables la ruta de donde están los archivos a enviar y donde se guardarán
            string sendFilesFolder = System.IO.Path.Combine(basePath, "TransferenciaP2P\\Send");
            string receiveFilesFolder = System.IO.Path.Combine(basePath, "TransferenciaP2P\\Recipt");
            // Se ingresan las ips de las pc a conectar junto con un Dictionary desde donde se guardan las variables de los labels, progressbar, etc, que se ve en la UI
            ips.Add("pc1", "192.168.100.34");
            ips.Add("pc2", "192.168.100.17");
            ips.Add("pc3", "192.168.0.5");
            labelPc1.Content = ips["pc1"];
            labelPc2.Content = ips["pc2"];
            labelPc3.Content = ips["pc3"];
            uiComponents = new Dictionary<string, UIElement>
            {
                { ips["pc1"], progressPc1 },
                { ips["pc1"]+"label", connectionStatusLabel1 },
                { ips["pc2"], progressPc2 },
                { ips["pc2"]+"label", connectionStatusLabel2 },
                { ips["pc3"], progressPc3 },
                { ips["pc3"]+"label", connectionStatusLabel3 }
            };
            myConfig = new FileTransferConfig
            {
                IP = GetLocalIPAddress(), // Se utiliza esta función para agregar de forma automatica la IP local. Nota: Puede tomar una IP incorrecta, en ese caso se deberá agregar la IP de forma manual.
                Port = DEFAULT_PORT,
                SendFolder = sendFilesFolder,
                ReceiveFolder = receiveFilesFolder
            };

            targets = new List<FileTransferConfig>
            {
                new FileTransferConfig { IP = ips["pc1"], Port = DEFAULT_PORT },
                new FileTransferConfig { IP = ips["pc2"], Port = DEFAULT_PORT },
                new FileTransferConfig { IP = ips["pc3"], Port = DEFAULT_PORT }
            };
            DateTime now = DateTime.Now.AddSeconds(30);
        }
        // Función que se invoca al dar clic en "Iniciar servidor" con el que el servidor quedará en el background escuchando entrada de los clientes.
        private void Button_Click(object sender, RoutedEventArgs e)
        {

            serverLabel.Content = "Iniciando";

            // Inicia el servidor en un hilo
            Thread serverThread = new Thread(() => StartServer(myConfig));
            serverThread.IsBackground = true;
            serverThread.Start();

            startButton.IsEnabled = false;
        }
        public void StartServer(FileTransferConfig config)
        {
            TcpListener server = new TcpListener(IPAddress.Parse(config.IP), config.Port);
            server.Start();
            serverLabel.Dispatcher.Invoke(() => serverLabel.Content = "Iniciando server");
            // Se genera un nuevo hilo donde estará corriendo en el servidor en el background
            Thread serverThread = new Thread(() =>
            {
                while (true)
                {
                    TcpClient client = server.AcceptTcpClient();
                    serverLabel.Dispatcher.Invoke(() => serverLabel.Content = "Escuchando peticiones");
                    Thread clientThread = new Thread(() =>
                    {
                        using (NetworkStream stream = client.GetStream())
                        {
                            serverLabel.Dispatcher.Invoke(() => serverLabel.Content = $"Client connected from {((IPEndPoint)client.Client.RemoteEndPoint).Address}");
                            Console.WriteLine($"Client connected from {((IPEndPoint)client.Client.RemoteEndPoint).Address}");

                            byte[] buffer = new byte[1024];
                            int bytesRead = stream.Read(buffer, 0, buffer.Length);
                            string transferTimeString = Encoding.UTF8.GetString(buffer, 0, bytesRead);

                            if (DateTime.TryParse(transferTimeString, out DateTime transferTime))
                            {
                                TimeTextBox.Dispatcher.Invoke(() => TimeTextBox.Text = transferTimeString.ToString());
                                _targetTime = transferTime;
                                Console.WriteLine($"Received transfer time: {transferTime}");

                                StartCountdownAsync(transferTime, SynchronizeAndTransferFiles, CountdownDisplay);
                            }
                            else
                            {
                                //// 1. Leer longitud del nombre del archivo
                                //byte[] fileNameLengthBytes = new byte[4];
                                //stream.Read(fileNameLengthBytes, 0, fileNameLengthBytes.Length);
                                //int fileNameLength = BitConverter.ToInt32(fileNameLengthBytes, 0);

                                //// 2. Leer el nombre del archivo
                                //byte[] fileNameBytes = new byte[fileNameLength];
                                //stream.Read(fileNameBytes, 0, fileNameBytes.Length);
                                //string fileName = System.Text.Encoding.UTF8.GetString(fileNameBytes); // ERROR Systemtimeout run out of memory. TODO: Corregir error para guardar correctamente el nombre del archivo entrante

                                // 3. Guardar el archivo con su nombre
                                // string filePath = System.IO.Path.Combine(config.ReceiveFolder, fileName);
                                string filePath = System.IO.Path.Combine(config.ReceiveFolder, Guid.NewGuid().ToString()); // Con Guid.NewGuid() se genera un hash unico para el archivo para evitar el error mencionado anteriormente.

                                using (FileStream fs = new FileStream(filePath, FileMode.Create, FileAccess.Write))
                                {
                                    stream.CopyTo(fs);
                                }
                            }
                        }
                        client.Close();
                    });
                    clientThread.Start();
                }
            });
            serverThread.IsBackground = true; // Permite que el thread se detenga al cerrar la app.
            serverThread.Start();
        }
        public void SendFile(FileTransferConfig config, string targetIP, int targetPort, string filePath, IProgress<int> progress, Label label)
        {   // En esta función se envía un nuevo archivo que se toma desde la carpeta Send, y se genera un nuevo hilo cada vez que se llama de forma iterativa.
            label.Dispatcher.Invoke(() => label.Content = "Iniciando conexión con: " + targetIP + " " + targetPort + "...");
            Thread sendThread = new Thread(() =>
            {
                try
                {
                    using (TcpClient client = new TcpClient())
                    {
                        label.Dispatcher.Invoke(() => label.Content = $"Conectando a: {targetIP}:{targetPort}");

                        client.Connect(targetIP, targetPort); // Connect to target
                        using (NetworkStream stream = client.GetStream())
                        {
                            if (client.Connected)
                            {
                                label.Dispatcher.Invoke(() =>
                                {
                                    label.Content = $"Conexión exitosa a: {targetIP}:{targetPort}";
                                    label.Foreground = new SolidColorBrush(Color.FromRgb(61, 98, 173));
                                });
                                Console.WriteLine($"Successfully connected to server {targetIP}:{targetPort}");
                            }
                            // Se envia metadata del archivo a enviar
                            string fileName = System.IO.Path.GetFileName(filePath);
                            byte[] fileNameBytes = System.Text.Encoding.UTF8.GetBytes(fileName);
                            byte[] fileNameLength = BitConverter.GetBytes(fileNameBytes.Length);

                            stream.Write(fileNameLength, 0, fileNameLength.Length);
                            stream.Write(fileNameBytes, 0, fileNameBytes.Length);

                            // Envio del archivo
                            using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read))
                            {
                                long totalBytes = fs.Length;
                                long bytesSent = 0;
                                byte[] buffer = new byte[8192];
                                int bytesRead;

                                while ((bytesRead = fs.Read(buffer, 0, buffer.Length)) > 0)
                                {   // En este loop, se calcula la cantidad de bytes enviados para mostrar en el Progressbar
                                    label.Dispatcher.Invoke(() =>
                                    {
                                        label.Content = $"Conexión exitosa a: {targetIP}:{targetPort}";
                                        label.Foreground = new SolidColorBrush(Color.FromRgb(61, 173, 89));
                                    });
                                    stream.Write(buffer, 0, bytesRead);
                                    bytesSent += bytesRead;
                                    int percentComplete = (int)((bytesSent * 100) / totalBytes);
                                    
                                    progress.Report(percentComplete);
                                }
                            }
                        }
                    }

                    // Se actualiza el Label de cada PC
                    label.Dispatcher.Invoke(() => label.Content = "Se ha completado en envío");

                }
                catch (Exception ex)
                {
                    // Desde esta sección se puede manejar los errores al enviar el archivo

                    // Optionally log the exception (e.g., to a file or logging system)
                    Console.WriteLine($"Error sending file: {ex}");
                }
            });

            sendThread.Start();
        }
        public void SynchronizeAndTransferFiles()
        {
            // Decrease the remaining time
            _remainingTime = _remainingTime.Subtract(TimeSpan.FromSeconds(1));

            // Update the countdown display
            CountdownDisplay.Dispatcher.Invoke(() => CountdownDisplay.Text = _remainingTime.ToString());

            // Stop the timer when the countdown reaches zero
            if (_remainingTime <= TimeSpan.Zero)
            {
                CountdownDisplay.Dispatcher.Invoke(() => CountdownDisplay.Text = "Sending");
            }
            // Obtén archivos a enviar
            string[] files = Directory.GetFiles(myConfig.SendFolder);

            // Envía archivos a cada destino
            foreach (var target in targets)
            {
                foreach (string file in files)
                {
                    IProgress<int> progress = new Progress<int>(percent =>
                    {
                        // Update the ProgressBar on the UI thread
                        var progressBar = (ProgressBar)uiComponents[target.IP];
                        progressBar.Dispatcher.Invoke(() => progressBar.Value = percent);
                    });

                    var label = (Label)uiComponents[target.IP + "label"];

                    SendFile(myConfig, target.IP, target.Port, file, progress, label);
                }
            }
        }

        private void SetTransferTime_Click(object sender, RoutedEventArgs e)
        {   // Función para enviar la hora a la que se enviará los archivos, este se invoca al dar click en Set Transfer Time y posteriormente se envía la fecha y hora a todos las pc
            try
            {
                // Get selected date and time
                DateTime selectedDate = DatePicker.SelectedDate ?? DateTime.Today;
                TimeSpan selectedTime = TimeSpan.Parse(TimeTextBox.Text);
                DateTime transferTime = selectedDate.Date + selectedTime;

                if (transferTime <= DateTime.Now)
                {
                    MessageBox.Show("Selected time must be in the future.", "Invalid Time", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Broadcast the selected time to clients
                string transferTimeString = transferTime.ToString("o");
                StatusText.Text = "Status: Broadcasting transfer time...";

                StartCountdownAsync(transferTime, SynchronizeAndTransferFiles, CountdownDisplay); // Función que maneja la función para enviar los archivos y empieza la cuenta regresiva.

                BroadcastTransferTimeAsync(transferTimeString, targets); // Función que se ejecuta en un hilo para enviar de forma paralela

                StatusText.Text = $"Status: Transfer time set to {transferTime}. Waiting for transfer...";

            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        private void BroadcastTransferTimeAsync(string transferTimeString, List<FileTransferConfig> targets)
        {
            foreach (var target in targets)
            {
                // Start a new thread for each target
                Thread thread = new Thread(() =>
                {
                    try
                    {
                        using (var client = new TcpClient())
                        {
                            client.Connect(target.IP, target.Port);
                            byte[] data = Encoding.UTF8.GetBytes(transferTimeString);
                            client.GetStream().Write(data, 0, data.Length);
                            Console.WriteLine($"Successfully sent to {target.IP}");
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Failed to send to {target.IP}: {ex.Message}");
                    }
                });

                thread.IsBackground = true; // Ensure thread does not block application exit
                thread.Start();
            }

            // The function will return immediately after starting all threads
            Console.WriteLine("Broadcasting initiated. Execution continues...");
        }

        static string GetLocalIPAddress()
        {
            string localIP = string.Empty;
            foreach (var host in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
            {
                // Filter for IPv4 addresses
                if (host.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                {
                    localIP = host.ToString();
                    break; // Stop at the first IPv4 address
                }
            }
            return localIP;
        }

        static string GetRepositoryRootPath()
        {
            string currentDirectory = Directory.GetCurrentDirectory();

            // Traverse up the directory tree until you find a ".git" folder
            while (currentDirectory != null)
            {
                if (Directory.Exists(System.IO.Path.Combine(currentDirectory, ".git")))
                {
                    return currentDirectory; // Return the root directory of the repo
                }

                // Move up one directory level
                currentDirectory = Directory.GetParent(currentDirectory)?.FullName;
            }

            return null; // Return null if no root directory with a ".git" folder is found
        }

        public static void StartCountdownAsync(DateTime targetDateTime, Action onCountdownFinished, TextBlock outputTextBlock = null)
        {
            if (targetDateTime <= DateTime.Now)
            {
                throw new ArgumentException("Target time must be in the future.");
            }

            Thread countdownThread = new Thread(() =>
            {
                try
                {
                    while (true)
                    {
                        TimeSpan remainingTime = targetDateTime - DateTime.Now;

                        if (remainingTime <= TimeSpan.Zero)
                        {
                            if (outputTextBlock != null)
                            {
                                outputTextBlock.Dispatcher.Invoke(() =>
                                    outputTextBlock.Text = "Sending files");
                            }

                            // Call the specified action after the countdown finishes
                            onCountdownFinished?.Invoke();
                            break;
                        }

                        if (outputTextBlock != null)
                        {
                            string remainingTimeText = remainingTime.ToString(@"dd\.hh\:mm\:ss");
                            outputTextBlock.Dispatcher.Invoke(() =>
                                outputTextBlock.Text = remainingTimeText);
                        }

                        Thread.Sleep(1000); // Pause for 1 second
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error in countdown: {ex.Message}");
                }
            });

            countdownThread.IsBackground = true;
            countdownThread.Start();
        }
    }
}
