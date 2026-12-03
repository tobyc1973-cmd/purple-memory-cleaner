using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace PurpleMemoryCleaner.Models
{
    public class ProcessItem : INotifyPropertyChanged
    {
        private string _status = "Normal";
        private bool _isQuenching = false;
        private double _memoryMb;
        private string _memoryFormatted = "";
        private double _impactPercent;

        public int Pid { get; set; }
        public string Name { get; set; } = "";
        public string ExecutablePath { get; set; } = "";

        public double MemoryMb
        {
            get => _memoryMb;
            set
            {
                if (_memoryMb != value)
                {
                    _memoryMb = value;
                    OnPropertyChanged();
                    UpdateFormattedMemory();
                }
            }
        }

        public string MemoryFormatted
        {
            get => _memoryFormatted;
            private set
            {
                if (_memoryFormatted != value)
                {
                    _memoryFormatted = value;
                    OnPropertyChanged();
                }
            }
        }

        public double ImpactPercent
        {
            get => _impactPercent;
            set
            {
                if (_impactPercent != value)
                {
                    _impactPercent = value;
                    OnPropertyChanged();
                }
            }
        }

        public string Status
        {
            get => _status;
            set
            {
                if (_status != value)
                {
                    _status = value;
                    OnPropertyChanged();
                }
            }
        }

        public bool IsQuenching
        {
            get => _isQuenching;
            set
            {
                if (_isQuenching != value)
                {
                    _isQuenching = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(CanQuench));
                }
            }
        }

        public bool CanQuench => !_isQuenching;

        private void UpdateFormattedMemory()
        {
            if (_memoryMb >= 1024.0)
            {
                MemoryFormatted = $"{(_memoryMb / 1024.0):F2} GB";
            }
            else
            {
                MemoryFormatted = $"{_memoryMb:F1} MB";
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
