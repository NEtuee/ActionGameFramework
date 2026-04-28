namespace GameFramework
{
	public sealed class TextArbitrationPolicy
	{
		public bool ShouldSuppressSpeech(bool isNarrativeRunning)
		{
			return isNarrativeRunning;
		}
	}
}