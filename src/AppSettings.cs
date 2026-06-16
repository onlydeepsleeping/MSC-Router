using System.Threading;

namespace MSC_Router_UI
{
    public class AppSettings
    {
        // Initialize variables, set defaults
        private readonly Lock _lock = new();
        private bool _filterGoOnly = true;
        private bool _filterNumberEnabled = false;
        private double _filterNumberLimit = 1000;
        private bool _filterExecEnabled = true;
        private string _filterExecValue = "1";
        private bool _filterPageEnabled = true;
        private string _filterPageValue = "1";
        private bool _sendEnabled = false;
        private int _mscInPort = 6004;                  // default port, needed for listening on startup, can be overwritten in settings
        private int _mscOutPort  = 6005;
        private string _mscOutIp = "127.0.0.1";
        private string _selectedNic = "";
        private bool _detailedLogEnabled = false;

        // Called by background thread to get state of settings for processing messages
        public bool FilterGoOnly { get { lock (_lock) return _filterGoOnly; } }
        public bool FilterNumberEnabled { get { lock (_lock) return _filterNumberEnabled; } }
        public double FilterNumberLimit { get { lock (_lock) return _filterNumberLimit; } }
        public bool FilterExecEnabled { get { lock (_lock) return _filterExecEnabled; } }
        public string FilterExecValue { get { lock (_lock) return _filterExecValue; } }
        public bool FilterPageEnabled { get { lock (_lock) return _filterPageEnabled; } }
        public string FilterPageValue { get { lock (_lock) return _filterPageValue; } }
        public bool SendEnabled { get { lock (_lock) return _sendEnabled; } }
        public int MscInPort { get { lock (_lock) return _mscInPort; } }
        public int MscOutPort { get { lock (_lock) return _mscOutPort; } }
        public string  SelectedNic { get { lock (_lock) return _selectedNic; } }
        public bool DetailedLogEnabled { get { lock (_lock) return _detailedLogEnabled; } }
        
        // Called when applying settings
        public void Apply(
            bool filterGoOnly,
            bool filterNumberEnabled,
            double filterNumberLimit,
            bool filterExecEnabled,
            string filterExecValue,
            bool filterPageEnabled,
            string filterPageValue,
            bool sendEnabled,
            int mscInPort,
            int mscOutPort,
            string selectedNic,
            bool detailedLogEnabled)
        {
            lock (_lock)
            {
                _filterGoOnly = filterGoOnly;
                _filterNumberEnabled = filterNumberEnabled;
                _filterNumberLimit = filterNumberLimit;
                _filterExecEnabled = filterExecEnabled;
                _filterExecValue = filterExecValue;
                _filterPageEnabled = filterPageEnabled;
                _filterPageValue = filterPageValue;
                _sendEnabled = sendEnabled;
                _mscInPort = mscInPort;
                _mscOutPort = mscOutPort;
                _selectedNic = selectedNic;
                _detailedLogEnabled = detailedLogEnabled;
            }
        }
    }
}
