namespace MenuLab.IntegrationTests.Infrastructure;

/// <summary>One API host per test class (xUnit class fixture), sharing the run-wide <see cref="TestEnvironment"/>.</summary>
public sealed class ApiFixture(TestEnvironment environment) : MenuLabApiFactory(environment);
