using System;

namespace ECS
{
    public interface IGameSystem
    {
        string Name { get; }
        void Update(World world);
    }

    public interface IFeatureModule
    {
        string Name { get; }
        void Register(World world);
    }

    public interface IGameSystemDecorator : IGameSystem
    {
        IGameSystem Inner { get; }
    }

    public sealed class DelegateGameSystem : IGameSystem
    {
        private Action<World> action_;

        public string Name { get; private set; }

        public DelegateGameSystem(string name, Action<World> action)
        {
            if (action == null) throw new ArgumentNullException("action");
            Name = string.IsNullOrEmpty(name) ? action.Method.Name : name;
            action_ = action;
        }

        public void Update(World world)
        {
            action_(world);
        }

        internal void ReplaceAction(Action<World> action)
        {
            if (action == null) throw new ArgumentNullException("action");
            action_ = action;
            if (!string.IsNullOrEmpty(action.Method.Name))
                Name = action.Method.Name;
        }
    }

    public abstract class GameSystemDecorator : IGameSystemDecorator
    {
        public IGameSystem Inner { get; private set; }

        public virtual string Name
        {
            get { return Inner.Name; }
        }

        protected GameSystemDecorator(IGameSystem inner)
        {
            if (inner == null) throw new ArgumentNullException("inner");
            Inner = inner;
        }

        public abstract void Update(World world);
    }

    public sealed class ConditionalSystemDecorator : GameSystemDecorator
    {
        private readonly Func<World, bool> condition_;

        public ConditionalSystemDecorator(IGameSystem inner, Func<World, bool> condition)
            : base(inner)
        {
            if (condition == null) throw new ArgumentNullException("condition");
            condition_ = condition;
        }

        public override void Update(World world)
        {
            if (condition_(world))
                Inner.Update(world);
        }
    }

    public sealed class ExceptionShieldSystemDecorator : GameSystemDecorator
    {
        private readonly Action<Exception> onError_;

        public ExceptionShieldSystemDecorator(IGameSystem inner, Action<Exception> onError)
            : base(inner)
        {
            onError_ = onError;
        }

        public override void Update(World world)
        {
            try
            {
                Inner.Update(world);
            }
            catch (Exception ex)
            {
                if (onError_ != null)
                    onError_(ex);
                else
                    Console.WriteLine("[SystemError] " + Name + ": " + ex.Message);
            }
        }
    }
}
