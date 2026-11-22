using MenuLab.SharedKernel.Results;
using MenuLab.SharedKernel.Tenancy;

namespace MenuLab.UnitTests.SharedKernel;

public class ValidatorTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Required_rejects_missing_values(string? value)
    {
        var v = new Validator().Required(value, "name");
        Assert.True(v.HasErrors);
        Assert.Equal(["This field is required."], v.Errors["name"]);
    }

    [Fact]
    public void Required_rejects_values_over_max_length()
    {
        var v = new Validator().Required(new string('x', 11), "name", maxLength: 10);
        Assert.Contains("at most 10", v.Errors["name"].Single());
    }

    [Fact]
    public void Valid_input_gives_success()
    {
        var result = new Validator().Required("Pizza Roma", "name").Check(true, "x", "never").ToResult();
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Errors_accumulate_per_field_and_convert_to_a_validation_error()
    {
        var error = new Validator()
            .Add("currency", "Unknown currency.")
            .Add("currency", "Second message.")
            .Check(false, "timeZone", "Unknown time zone.")
            .ToError();

        Assert.Equal(ErrorKind.Validation, error.Kind);
        Assert.Equal(2, error.Fields!["currency"].Length);
        Assert.Single(error.Fields["timeZone"]);
    }

    [Fact]
    public void Merge_prefixes_nested_fields()
    {
        var nested = new Validator().Add("currency", "Unknown currency.").Errors;
        var v = new Validator().Merge(nested, "location");
        Assert.True(v.Errors.ContainsKey("location.currency"));
    }

    [Fact]
    public void Result_of_T_exposes_value_or_error()
    {
        Result<int> ok = 42;
        Result<int> failed = Error.NotFound("brand");

        Assert.Equal(42, ok.Value);
        Assert.False(failed.IsSuccess);
        Assert.Equal(ErrorKind.NotFound, failed.Error!.Kind);
        Assert.Throws<InvalidOperationException>(() => failed.Value);
    }

    [Fact]
    public void Tenant_context_cannot_switch_organization()
    {
        var tenant = new TenantContext();
        var org = Guid.NewGuid();
        tenant.SetTenant(org);
        tenant.SetTenant(org, brandId: Guid.NewGuid());

        Assert.Throws<TenantIsolationException>(() => tenant.SetTenant(Guid.NewGuid()));
    }
}
