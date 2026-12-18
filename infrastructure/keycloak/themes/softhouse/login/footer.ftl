<#macro content>
<#if pageId == "login" && properties.demoPassword?has_content>
<section class="demo">
  <h2>${msg("demoTitle")}</h2>
  <p>${msg((usernameHidden??)?then("demoPasswordHint", "demoHint"))} <code>${properties.demoPassword}</code></p>
  <#-- When Keycloak asks somebody it knows for the password again, it accepts only that person. -->
  <#if !usernameHidden??>
  <ul>
    <#list properties.demoAccounts?split(";") as account>
    <#assign parts = account?split("|")>
    <li>
      <form action="${url.loginAction}" method="post">
        <input type="hidden" name="username" value="${parts[0]}">
        <input type="hidden" name="password" value="${properties.demoPassword}">
        <button type="submit"><strong>${parts[1]}</strong> <code>${parts[0]}</code><span>${parts[2]}</span></button>
      </form>
    </li>
    </#list>
  </ul>
  </#if>
</section>
</#if>
</#macro>
