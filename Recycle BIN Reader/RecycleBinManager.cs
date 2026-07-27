using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;
using System.Security.Principal;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Windows.Media.Imaging;

namespace RecycleBINReader
{
    public class RecycleBinManager
    {
        public List<RecycleBin> Recyclers = new List<RecycleBin>();

        public void ScanRecyclers(char driveLetter)
        {
            ScanRecyclers(driveLetter, (a, b, c) => { });
        }

        public void ScanRecyclers(char driveLetter, Action<int, int, RecycleBin> callback)
        {
            string recyclerRoot = driveLetter + @":\$Recycle.Bin";
            int i = 0;
            string[] directories = Directory.GetDirectories(recyclerRoot);
            foreach (string directory in directories)
            {
                RecycleBin recycler = new RecycleBin(directory);
                Recyclers.Add(recycler);
                callback(directories.Length, ++i, recycler);
            }
        }

        public List<RecycleBinDrive> GetRecycleBinDrives()
        {
            DriveInfo[] drives = DriveInfo.GetDrives();
            List<RecycleBinDrive> recyclableDrives = new List<RecycleBinDrive>();

            foreach (DriveInfo drive in drives)
                if (drive.IsReady == true && Directory.Exists(drive.Name + "$Recycle.Bin"))
                    recyclableDrives.Add(new RecycleBinDrive { Name = drive.VolumeLabel, Letter = drive.Name.ToCharArray()[0], Path = drive.Name, Icon = ShellIconManager.GetIconBitmapSourceFromPath(drive.Name, true, true) });
            return recyclableDrives;
        }
    }

    public class RecycleBin
    {
        public SecurityIdentifier SID { get; private set; }
        public string AccountName { get; private set; }
        public string ProfilePath { get; private set; }
        public bool HasName { get; private set; }
        public List<RecycleBinFile> RecycledFiles = new List<RecycleBinFile>();

        public string RecycleBinPath { get; private set; }
        public RecycleBinInfo Info { get; private set; }

        public RecycleBin(string path)
        {
            RecycleBinPath = path;
            string sid = Path.GetFileName(path);
            SID = new SecurityIdentifier(sid);
            try
            {
                AccountName = SID.Translate(typeof(NTAccount)).ToString();

            }
            catch { }
            try
            {
                RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\" + sid);
                ProfilePath = key.GetValue("ProfileImagePath") as string;
            }
            catch { }

            try
            {
                Info = GetInfo();
            }
            catch { }
            
            Console.WriteLine(AccountName);
        }

        public void RefreshRecycledFiles()
        {
            foreach (string file in Directory.GetFiles(RecycleBinPath))
                try
                {
                    RecycledFiles.Add(new RecycleBinFile(file));
                }
                catch { throw; }
        }

        public RecycleBinInfo GetInfo()
        {
            RecycleBinInfo info = new RecycleBinInfo();
            try
            {
                string[] files = Directory.GetFiles(RecycleBinPath);
                string[] directories = Directory.GetDirectories(RecycleBinPath);
                info.IsReadable = true;
                info.DirectoryCount = directories.Length;
                info.ExpectedSize = files.Sum(filePath => new FileInfo(filePath).Length);
                info.ActualSize = files.Sum(filePath => new FileInfo(filePath).Length);

                info.InfoFileCount = 0;

                info.RecycledFileCount = 0;

                foreach (string file in files)
                {
                    char[] tokens = Path.GetFileName(file).ToCharArray();
                    if (tokens[0] == '$')
                        if (tokens[1] == 'R') info.RecycledFileCount++;
                        else if (tokens[1] == 'I') info.InfoFileCount++;
                }

                foreach (string directory in directories)
                {
                    try
                    {
                        var subInfo = RecurseDirectory(RecycleBinPath);
                        info.ActualSize += subInfo.Item1;
                        info.RecycledFileCount += subInfo.Item2;
                        info.DirectoryCount += subInfo.Item3;
                    }
                    catch { }
                }
            }
            catch
            {
                info.IsReadable = false;
            }
            return info;
        }

        private Tuple<long, int, int> RecurseDirectory(string path)
        {
            string[] files = Directory.GetFiles(path);
            string[] directories = Directory.GetDirectories(path);
            long fileSum = files.Sum(file => new FileInfo(file).Length);
            int fileCount = files.Length;
            int directoryCount = directories.Length;
            foreach (string directory in directories)
            {
                try
                {
                    var info = RecurseDirectory(directory);
                    fileSum += info.Item1;
                    fileCount += info.Item2;
                    directoryCount += info.Item3;
                }
                catch { }
            }
            return new Tuple<long, int, int>(
                fileSum,
                fileCount,
                directoryCount
                );
        }

        public void GetRecycledFiles(Action<int, int, RecycleBinFile> callback)
        {
            try
            {
                List<string> testedFiles = new List<string>();
                string[] files = Directory.GetFiles(RecycleBinPath);
                int i = 0;
                foreach (string file in files)
                    try
                    {
                        string genericFileName = file.Replace("$I", "$R");
                        if (testedFiles.IndexOf(genericFileName) == -1)
                        {
                            testedFiles.Add(genericFileName);
                            RecycleBinFile recycleBinFile = new RecycleBinFile(file);
                            RecycledFiles.Add(recycleBinFile);
                            callback(files.Length, ++i, recycleBinFile);
                        }
                    }
                    catch
                    {
                        i++;
                        throw;
                    }
            }
            catch { throw; }
        }
    }

    public struct RecycleBinInfo
    {
        public bool IsReadable { get; set; }
        public int InfoFileCount { get; set; }
        public int RecycledFileCount { get; set; }
        public int DirectoryCount { get; set; }
        public long ExpectedSize { get; set; }
        public long ActualSize { get; set; }
    }

    public interface IRecyclableManager
    {

    }

    public interface IRecyclableFile
    {
        long Size { get; }
        long SizeOnDisk { get; }
        DateTime Date { get; }
        bool IsDirectory { get; }
    }

    public interface IRecyclableDrive
    {
        string Path { get; set; }
        string Name { get; set; }
        char Letter { get; set; }
    }

    public class RecycleBinFile : IRecyclableFile
    {
        public long Size { get; private set; }
        public long SizeOnDisk { get; private set; }
        public string ParentDirectory { get; private set; }
        public string RecycledFullName { get; private set; }
        public string InfoFullName { get; private set; }
        public string OriginalFullName { get; private set; }
        public string OriginalName { get; private set; }
        public string RecycledName { get; private set; }
        public string InfoName { get; private set; }
        public bool IsRecycledFile { get; private set; }
        public bool IsInfoPresent { get; private set; }
        public bool IsDataPresent { get; private set; }
        public string ID { get; private set; }
        public DateTime Date { get; private set; }
        public bool IsCorrupt { get; private set; }
        public bool VisibleInRecycleBin { get { return !IsCorrupt; } }
        public bool IsInfoCorrupt { get; private set; }
        public bool IsDirectory { get { return !IsFile; } private set { IsFile = !value; } }
        public bool IsFile { get; private set; }
        public BitmapSource Icon { get; private set; }

        public RecycleBinFile(string path)
        {
            IsCorrupt = true;
            IsInfoCorrupt = true;
            IsFile = true;
            char[] fileTokens = Path.GetFileName(path).ToCharArray();
            IsRecycledFile = fileTokens[0] == '$' && (fileTokens[1] == 'I' || fileTokens[1] == 'R');
            if (IsRecycledFile)
            {

                ParentDirectory = Path.GetDirectoryName(path);
                string fileName = Path.GetFileName(path);
                InfoFullName = Path.Combine(ParentDirectory, InfoName = fileName.Replace("$R", "$I"));
                RecycledFullName = Path.Combine(ParentDirectory, RecycledName = fileName.Replace("$I", "$R"));
                IsInfoPresent = File.Exists(InfoFullName);
                if (IsDataPresent = File.Exists(RecycledFullName))
                {
                    IsFile = true;
                    SizeOnDisk = new FileInfo(RecycledFullName).Length;
                }
                else if (IsDataPresent = Directory.Exists(RecycledFullName))
                    IsDirectory = true;

                try
                {
                    if (IsDataPresent) Icon = ShellIconManager.GetIconBitmapSourceFromPath(RecycledFullName, true, true);
                    else if (IsInfoPresent) Icon = ShellIconManager.GetIconBitmapSourceFromPath(InfoFullName, true, true);
                }
                catch { }

                if (IsInfoPresent)
                    using (FileStream stream = File.OpenRead(InfoFullName))
                    {
                        byte[] headerBuffer = new byte[24];
                        stream.Read(headerBuffer, 0, 24);

                        long header = BitConverter.ToInt64(headerBuffer, 0);
                        Size = BitConverter.ToInt64(headerBuffer, 8);
                        long date = BitConverter.ToInt64(headerBuffer, 16);
                        Date = new DateTime(date).AddYears(1600);

                        long pathBufferSize = 520;
                        switch (header)
                        {
                            case 0:
                                if (Size == 0 && date == 0) IsCorrupt = true;
                                break;
                            case 1:
                                pathBufferSize = stream.Length - 24;
                                break;
                            case 2:
                                byte[] pathLengthBuffer = new byte[2];
                                stream.Read(pathLengthBuffer, 0, 2);
                                pathBufferSize = BitConverter.ToInt16(pathLengthBuffer, 0) * 2; // Size is the amount of characters. Unicode characters are 2 bytes wide.
                                break;
                        }

                        byte[] pathBuffer = new byte[pathBufferSize];
                        stream.Read(pathBuffer, 0, pathBuffer.Length);
                        OriginalFullName = Encoding.Unicode.GetString(pathBuffer).Trim('\0');
                        OriginalName = Path.GetFileName(OriginalFullName);
                        IsInfoCorrupt = !(stream.Length == 544 && header == 1 && Date < DateTime.Now && Date != new DateTime(1600, 1, 1));
                    }

                IsCorrupt = !(IsDataPresent && (IsInfoPresent && new FileInfo(InfoFullName).Length == 544));
            }
        }
    }

    public struct RecycleBinDrive : IRecyclableDrive
    {
        public BitmapSource Icon { get; set; }
        public string Path { get; set; }
        public string Name { get; set; }
        public char Letter { get; set; }
    }

    public class RecyclerManager
    {
        
    }

    /// <summary>
    /// Windows XP Recycler.
    /// </summary>
    public class Recycler
    {
        public SecurityIdentifier SID { get; private set; }
        public Recycler(string path)
        {
            string ssdl = Path.GetFileName(path);
            SID = new SecurityIdentifier(ssdl);
            string[] files = Directory.GetFiles(path);
            string info2Path = Path.Combine(path, "INFO2");
            if (File.Exists(info2Path))
            {
                FileStream stream = File.OpenRead(info2Path);
                //stream.Read(
            }
        }
    }

    public struct RecyclerDrive : IRecyclableDrive
    {
        public string Path { get; set; }
        public string Name { get; set; }
        public char Letter { get; set; }
    }
}
