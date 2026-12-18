using UDM08.Shared.Enums;

namespace UDM08.Shared.Protocol;

public static class FrameValidator
{
    public static void ValidatePayloadLength(int payloadLength)
    {
        if (payloadLength <= 0)
        {
            throw new ProtocolException(ErrorCode.InvalidFrame);
        }

        if (payloadLength > ProtocolConstants.MaxPayloadSizeBytes)
        {
            throw new ProtocolException(ErrorCode.PayloadTooLarge);
        }
    }
}
