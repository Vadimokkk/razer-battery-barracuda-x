using System;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;

namespace RazerBatteryApp
{
    internal sealed class BatteryPublisherService : ServiceBase
    {
        internal const string PipeName = "RazerBatteryBatteryPublisher";
        internal const string Name = "RazerBatteryPublisher";
        const string BluetoothBatteryProperty = "104EA319-6EE2-4701-BD47-8DDBF425BBE5";
        const int BluetoothBatteryPropertyId = 2;
        const uint DevPropTypeByte = 3;
        const uint DevPropTypeEmpty = 0;
        const uint ConfigRetSuccess = 0;

        readonly object pipeGate = new object();
        volatile bool stopping;
        Thread listener;
        NamedPipeServerStream activePipe;
        string lastDeviceInstanceId;

        public BatteryPublisherService()
        {
            ServiceName = Name;
            CanStop = true;
            AutoLog = false;
        }

        protected override void OnStart(string[] args)
        {
            stopping = false;
            listener = new Thread(ListenForUpdates);
            listener.IsBackground = true;
            listener.Name = "Razer Battery Settings Publisher";
            listener.Start();
        }

        protected override void OnStop()
        {
            stopping = true;
            lock (pipeGate)
            {
                if (activePipe != null)
                {
                    try { activePipe.Dispose(); } catch { }
                    activePipe = null;
                }
            }
            if (listener != null && listener != Thread.CurrentThread) listener.Join(1500);
            try
            {
                string currentDeviceInstanceId = RazerBarracudaBattery.Monitor.GetBatteryPropertyInstanceId();
                if (!String.IsNullOrEmpty(currentDeviceInstanceId)) RemoveBatteryProperty(currentDeviceInstanceId);
            }
            catch { }
            if (!String.IsNullOrEmpty(lastDeviceInstanceId)) RemoveBatteryProperty(lastDeviceInstanceId);
        }

        void ListenForUpdates()
        {
            while (!stopping)
            {
                NamedPipeServerStream pipe = null;
                try
                {
                    PipeSecurity security = new PipeSecurity();
                    SecurityIdentifier authenticatedUsers = new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null);
                    SecurityIdentifier localSystem = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
                    security.AddAccessRule(new PipeAccessRule(authenticatedUsers, PipeAccessRights.ReadWrite, AccessControlType.Allow));
                    security.AddAccessRule(new PipeAccessRule(localSystem, PipeAccessRights.FullControl, AccessControlType.Allow));
                    pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                        PipeOptions.None, 1024, 1024, security);
                    lock (pipeGate) activePipe = pipe;
                    pipe.WaitForConnection();
                    using (StreamReader reader = new StreamReader(pipe, Encoding.UTF8, false, 1024, true))
                    {
                        string message = reader.ReadLine();
                        if (!stopping) ProcessMessage(message);
                    }
                }
                catch (ObjectDisposedException) { if (!stopping) Log("Pipe closed unexpectedly."); }
                catch (IOException) { if (!stopping) Log("Pipe communication failed."); }
                catch (Exception ex) { if (!stopping) Log("Publisher error: " + ex.GetType().Name); }
                finally
                {
                    lock (pipeGate) if (Object.ReferenceEquals(activePipe, pipe)) activePipe = null;
                    if (pipe != null) pipe.Dispose();
                }
            }
        }

        void ProcessMessage(string message)
        {
            if (String.IsNullOrEmpty(message) || message.Length > 1200) return;
            string[] fields = message.Split('|');
            if (fields.Length != 3) return;

            int percent;
            if (!Int32.TryParse(fields[1], out percent) || percent < 0 || percent > 100) return;

            string instanceId;
            try { instanceId = Encoding.UTF8.GetString(Convert.FromBase64String(fields[2])); }
            catch { return; }
            if (!IsBarracudaHidNode(instanceId)) return;

            if (String.Equals(fields[0], "SET", StringComparison.Ordinal))
            {
                if (SetBatteryProperty(instanceId, percent)) lastDeviceInstanceId = instanceId;
            }
            else if (String.Equals(fields[0], "CLEAR", StringComparison.Ordinal))
            {
                RemoveBatteryProperty(instanceId);
                lastDeviceInstanceId = instanceId;
            }
        }

        static bool IsBarracudaHidNode(string instanceId)
        {
            if (String.IsNullOrEmpty(instanceId)) return false;
            return instanceId.StartsWith("HID\\VID_1532&PID_0550&", StringComparison.OrdinalIgnoreCase) ||
                instanceId.StartsWith("HID\\VID_1532&PID_0552&", StringComparison.OrdinalIgnoreCase);
        }

        static bool SetBatteryProperty(string instanceId, int percent)
        {
            uint devInst;
            int locate = CM_Locate_DevNodeW(out devInst, instanceId, 0);
            if (locate != ConfigRetSuccess) { Log("Could not find Razer HID node: " + locate); return false; }

            DEVPROPKEY key = CreateBatteryKey();
            byte current;
            if (TryReadBattery(devInst, ref key, out current) && current == percent) return true;

            byte[] value = { (byte)percent };
            int result = CM_Set_DevNode_PropertyW(devInst, ref key, DevPropTypeByte, value, 1, 0);
            if (result != ConfigRetSuccess) { Log("Could not update battery property: " + result); return false; }
            return true;
        }

        static void RemoveBatteryProperty(string instanceId)
        {
            uint devInst;
            int locate = CM_Locate_DevNodeW(out devInst, instanceId, 0);
            if (locate != ConfigRetSuccess) return;

            DEVPROPKEY key = CreateBatteryKey();
            byte ignored;
            if (!TryReadBattery(devInst, ref key, out ignored)) return;

            int result = CM_Set_DevNode_PropertyW(devInst, ref key, DevPropTypeEmpty, null, 0, 0);
            if (result != ConfigRetSuccess) Log("Could not remove battery property: " + result);
        }

        static bool TryReadBattery(uint devInst, ref DEVPROPKEY key, out byte value)
        {
            byte[] buffer = { 0 };
            uint type;
            uint size = 1;
            int result = CM_Get_DevNode_PropertyW(devInst, ref key, out type, buffer, ref size, 0);
            value = buffer[0];
            return result == ConfigRetSuccess && type == DevPropTypeByte && size == 1 && value <= 100;
        }

        static DEVPROPKEY CreateBatteryKey()
        {
            return new DEVPROPKEY { fmtid = new Guid(BluetoothBatteryProperty), pid = BluetoothBatteryPropertyId };
        }

        static void Log(string message)
        {
            try
            {
                string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "RazerBattery");
                Directory.CreateDirectory(directory);
                File.AppendAllText(Path.Combine(directory, "publisher.log"), DateTime.UtcNow.ToString("o") + " " + message + Environment.NewLine);
            }
            catch { }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DEVPROPKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Locate_DevNodeW(out uint devInst, string deviceId, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Set_DevNode_PropertyW(uint devInst, ref DEVPROPKEY key, uint propertyType, byte[] buffer, uint bufferSize, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_DevNode_PropertyW(uint devInst, ref DEVPROPKEY key, out uint propertyType, byte[] buffer, ref uint bufferSize, uint flags);
    }
}
