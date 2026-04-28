namespace GameFramework
{
	public readonly struct MessageSymbol
	{
		private readonly short _messageIndex;

		internal MessageSymbol(short messageIndex)
		{
			_messageIndex = messageIndex;
		}

		public bool IsFail => _messageIndex >= 0;
		public bool IsSuccess => _messageIndex < 0;

		internal int MessageIndex => _messageIndex;

		public static MessageSymbol None => new MessageSymbol(-1);
	}

	public static class MessageCatalog
	{
		private static readonly System.Collections.Generic.List<string> kMessages = new System.Collections.Generic.List<string>();

		public static readonly MessageSymbol ErrInventoryNoEmptySlot = Register("인벤토리에 빈칸이 없습니다.");
		public static readonly MessageSymbol ErrInventoryUnavailable = Register("인벤토리를 사용할 수 없습니다.");
		public static readonly MessageSymbol ErrInvalidTargetItem = Register("획득할 수 없는 아이템입니다.");

		public static bool TryResolve(MessageSymbol symbol, out string message)
		{
			if (symbol.IsFail == false)
			{
				message = string.Empty;
				return false;
			}

			int messageIndex = symbol.MessageIndex;
			if (messageIndex < 0 || messageIndex >= kMessages.Count)
			{
				message = string.Empty;
				return false;
			}

			message = kMessages[messageIndex];
			return true;
		}

		private static MessageSymbol Register(string message)
		{
			kMessages.Add(message);
			return new MessageSymbol((short)(kMessages.Count - 1));
		}
	}
}
