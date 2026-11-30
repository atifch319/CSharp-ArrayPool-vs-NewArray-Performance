using System.Buffers;

namespace ArrayPoolPerformance.UnitTests;

/// <summary>
/// Test double for <see cref="ArrayPool{T}"/>. It records Rent and Return.
/// It does not imitate the internal buckets of <see cref="ArrayPool{T}.Shared"/>.
/// </summary>
internal sealed class TrackingArrayPool : ArrayPool<byte>
{
    public const byte UninitializedFill = 0xA5;
    public const byte PoisonFill = 0x5A;

    private readonly object _gate = new();
    private readonly bool _oversize;
    private readonly Dictionary<byte[], int> _outstanding = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<byte[]> _everRented = new(ReferenceEqualityComparer.Instance);
    private int _rentCount;
    private int _returnCount;
    private int _doubleReturnCount;
    private int _foreignReturnCount;
    private int _emptyOutstanding;

    public TrackingArrayPool(bool oversize = true)
    {
        _oversize = oversize;
    }

    public int RentCount
    {
        get { lock (_gate) return _rentCount; }
    }

    public int ReturnCount
    {
        get { lock (_gate) return _returnCount; }
    }

    public int DoubleReturnCount
    {
        get { lock (_gate) return _doubleReturnCount; }
    }

    public int ForeignReturnCount
    {
        get { lock (_gate) return _foreignReturnCount; }
    }

    public int Outstanding
    {
        get { lock (_gate) return _outstanding.Count + _emptyOutstanding; }
    }

    public bool LastClearArray
    {
        get { lock (_gate) return _lastClearArray; }
    }

    public bool LastTailPreserved
    {
        get { lock (_gate) return _lastTailPreserved; }
    }

    public int LastRequestedLength
    {
        get { lock (_gate) return _lastRequestedLength; }
    }

    public int LastRentedCapacity
    {
        get { lock (_gate) return _lastRentedCapacity; }
    }

    public byte[]? LastReturnedArray
    {
        get { lock (_gate) return _lastReturnedArray; }
    }

    private bool _lastClearArray;
    private bool _lastTailPreserved;
    private int _lastRequestedLength;
    private int _lastRentedCapacity;
    private byte[]? _lastReturnedArray;

    public override byte[] Rent(int minimumLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minimumLength);

        lock (_gate)
        {
            _rentCount++;
            _lastRequestedLength = minimumLength;
            if (minimumLength == 0)
            {
                _emptyOutstanding++;
                _lastRentedCapacity = 0;
                return Array.Empty<byte>();
            }

            int capacity = _oversize ? minimumLength + 64 : minimumLength;
            byte[] buffer = new byte[capacity];
            Array.Fill(buffer, UninitializedFill);
            _outstanding.Add(buffer, minimumLength);
            _everRented.Add(buffer);
            _lastRentedCapacity = capacity;
            return buffer;
        }
    }

    public override void Return(byte[] array, bool clearArray = false)
    {
        ArgumentNullException.ThrowIfNull(array);

        lock (_gate)
        {
            if (array.Length == 0)
            {
                if (_emptyOutstanding == 0)
                {
                    _doubleReturnCount++;
                    throw new InvalidOperationException("The empty buffer was returned more times than it was rented.");
                }

                _emptyOutstanding--;
                CompleteReturn(array, clearArray, tailPreserved: true);
                return;
            }

            if (!_outstanding.Remove(array, out int requested))
            {
                if (_everRented.Contains(array))
                {
                    _doubleReturnCount++;
                }
                else
                {
                    _foreignReturnCount++;
                }

                throw new InvalidOperationException("Returned a buffer that this pool does not have outstanding.");
            }

            bool tailPreserved = true;
            for (int i = requested; i < array.Length; i++)
            {
                if (array[i] != UninitializedFill)
                {
                    tailPreserved = false;
                    break;
                }
            }

            CompleteReturn(array, clearArray, tailPreserved);
            if (clearArray)
            {
                Array.Clear(array);
            }
            else
            {
                Array.Fill(array, PoisonFill);
            }
        }
    }

    private void CompleteReturn(byte[] array, bool clearArray, bool tailPreserved)
    {
        _returnCount++;
        _lastClearArray = clearArray;
        _lastTailPreserved = tailPreserved;
        _lastReturnedArray = array;
    }
}
