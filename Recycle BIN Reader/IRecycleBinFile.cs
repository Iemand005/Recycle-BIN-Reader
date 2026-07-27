using System;
namespace RecycleBINReader
{
    interface IRecycleBinFile
    {
        bool IsDataPresent { get; }
        bool IsDirectory { get; }
        bool IsInfoPresent { get; }
        long Size { get; }
        long SizeOnDisk { get; }
    }
}
