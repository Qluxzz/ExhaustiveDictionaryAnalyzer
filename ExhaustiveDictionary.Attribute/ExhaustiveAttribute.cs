namespace ExhaustiveDictionary
{
    /// <summary>
    /// Enable Exhaustive checks on Dictionary
    /// </summary>
    /// <remarks>
    /// This type is intentionally <c>internal</c>. The analyzer package ships this
    /// file as source that is compiled into every consuming project, so keeping it
    /// non-public gives each project its own private copy. That prevents CS0436
    /// ("type conflicts with the imported type") when several projects that include
    /// the attribute reference one another, so consumers no longer need to limit the
    /// attribute to a single project via IncludeAssets.
    ///
    /// This file is compiled into consumer projects, some of which enable implicit
    /// usings and some of which don't, so it uses no using directives: a redundant
    /// one would be reported as IDE0005 where implicit usings are on.
    /// </remarks>
    [global::System.AttributeUsage(
        global::System.AttributeTargets.Property | global::System.AttributeTargets.Field,
        AllowMultiple = false,
        Inherited = false
    )]
    internal class ExhaustiveAttribute : global::System.Attribute { }
}
