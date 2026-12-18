using Microsoft.VisualStudio.TestTools.UnitTesting;
using UDM08.Shared.Enums;
using UDM08.Shared.Protocol;

namespace UDM08.Tests;

[TestClass]
public class FrameValidatorTests
{
    [TestMethod]
    public void ValidatePayloadLength_WithValidSizes_ShouldPass()
    {
        FrameValidator.ValidatePayloadLength(1);
        FrameValidator.ValidatePayloadLength(1024);
        FrameValidator.ValidatePayloadLength(ProtocolConstants.MaxPayloadSizeBytes);
    }

    [TestMethod]
    public void ValidatePayloadLength_WithZeroOrNegative_ShouldThrowInvalidFrame()
    {
        var zeroException = Assert.ThrowsExactly<ProtocolException>(() => FrameValidator.ValidatePayloadLength(0));
        Assert.AreEqual(ErrorCode.InvalidFrame, zeroException.ErrorCode);

        var negativeException = Assert.ThrowsExactly<ProtocolException>(() => FrameValidator.ValidatePayloadLength(-1));
        Assert.AreEqual(ErrorCode.InvalidFrame, negativeException.ErrorCode);
    }

    [TestMethod]
    public void ValidatePayloadLength_Above64KiB_ShouldThrowPayloadTooLarge()
    {
        var exception = Assert.ThrowsExactly<ProtocolException>(
            () => FrameValidator.ValidatePayloadLength(ProtocolConstants.MaxPayloadSizeBytes + 1));

        Assert.AreEqual(ErrorCode.PayloadTooLarge, exception.ErrorCode);
    }
}
