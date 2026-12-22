namespace _1RM.View.Utils;

// The answer lives only in the password control, never in a persisted model.
internal sealed record SshChallengeViewModel(string Destination, string Prompt);
