namespace ReactiveVkrNoDepsDemo
{
    public sealed class PlayerModel
    {
        public readonly ReactiveProperty<int> HP = new ReactiveProperty<int>(100);
        public readonly ReactiveProperty<int> Score = new ReactiveProperty<int>(0);
        public readonly ReactiveProperty<int> Stamina = new ReactiveProperty<int>(75);
        public readonly ReactiveProperty<string> StateName = new ReactiveProperty<string>("Idle");
        public readonly ReactiveProperty<bool> IsGrounded = new ReactiveProperty<bool>(true);

        public int MaxHP => 100;
        public int MaxStamina => 100;

        public void Reset()
        {
            HP.Value = 100;
            Score.Value = 0;
            Stamina.Value = 75;
            StateName.Value = "Idle";
            IsGrounded.Value = true;
        }
    }
}
