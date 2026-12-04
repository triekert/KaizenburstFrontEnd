using Dna;
using Fasetto.Word.Core;
using Fasetto.Word.Core.ApiModels.Controls;
using Google.Apis.Drive.v3.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection.Metadata;
using System.Threading.Tasks;
using System.Web;
using static Dna.FrameworkDI;


namespace Fasetto.Word.Web.Server
{
    /// <summary>
    /// Manages the Web API calls
    /// </summary>
    [AuthorizeToken]
    public class ApiController : Controller
    {
        #region Private Members
        private readonly GoogleDriveService mGoogleDriveService;
        #endregion Private Members
        #region Protected Members

        /// <summary>
        /// The scoped Application context
        /// </summary>
        protected ApplicationDbContext mContext;

        /// <summary>
        /// The manager for handling user creation, deletion, searching, roles etc...
        /// </summary>
        protected UserManager<ApplicationUser> mUserManager;

        /// <summary>
        /// The manager for handling signing in and out for our users
        /// </summary>
        protected SignInManager<ApplicationUser> mSignInManager;



        #endregion

        #region Properties
        #region Public Properties



        /// <summary>
        /// A flag indicating if the login command is running
        /// </summary>
        public bool BulkReconBuildIsRunning { get; set; }

        /// <summary>
        /// Title to be published on Control
        /// </summary>
        public string ControlTitle { get; set; }
        //{get => mTableName;
        //    set
        //    {
        //        if (value == mTableName)
        //            return;

        //        mTableName = value;

        //    } }
        #endregion//Public Properties





        #endregion //Properties

        #region Constructor

        /// <summary>
        /// Default constructor
        /// </summary>
        /// <param name="context">The injected context</param>
        /// <param name="signInManager">The Identity sign in manager</param>
        /// <param name="userManager">The Identity user manager</param>
        /// <param name="googleDriveService">The </param>
        public ApiController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            GoogleDriveService googleDriveService) // Ensure this parameter is present
        {
            mContext = context;
            mUserManager = userManager;
            mSignInManager = signInManager;
            mGoogleDriveService = googleDriveService; // Ensure assignment here
        }

        #endregion

        #region Login / Register / Verify

        /// <summary>
        /// Tries to register for a new account on the server
        /// </summary>
        /// <param name="registerCredentials">The registration details</param>
        /// <returns>Returns the result of the register request</returns>
        [AllowAnonymous]
        [Route(ApiRoutes.Register)]
        public async Task<ApiResponse<RegisterResultApiModel>> RegisterAsync([FromBody]RegisterCredentialsApiModel registerCredentials)
        {
            // TODO: Localize all strings
            // The message when we fail to login
            var invalidErrorMessage = "Please provide all required details to register for an account";

            // The error response for a failed login
            var errorResponse = new ApiResponse<RegisterResultApiModel>
            {
                // Set error message
                ErrorMessage = invalidErrorMessage
            };

            // If we have no credentials...
            if (registerCredentials == null)
                // Return failed response
                return errorResponse;

            // Make sure we have a user name
            if (string.IsNullOrWhiteSpace(registerCredentials.Username))
                // Return error message to user
                return errorResponse;

            // Create the desired user from the given details
            var user = new ApplicationUser
            {
                UserName = registerCredentials.Username,
                FirstName = registerCredentials.FirstName,
                LastName = registerCredentials.LastName,
                Email = registerCredentials.Email
            };

            // Try and create a user
            var result = await mUserManager.CreateAsync(user, registerCredentials.Password);

            // If the registration was successful...
            if (result.Succeeded)
            {
                // Get the user details
                var userIdentity = await mUserManager.FindByNameAsync(user.UserName);

                // Send email verification
                await SendUserEmailVerificationAsync(user);

                // Return valid response containing all users details
                return new ApiResponse<RegisterResultApiModel>
                {
                    Response = new RegisterResultApiModel
                    {
                        FirstName = userIdentity.FirstName,
                        LastName = userIdentity.LastName,
                        Email = userIdentity.Email,
                        Username = userIdentity.UserName,
                        Token = userIdentity.GenerateJwtToken(),
                        Id = userIdentity.Id
                    }
                };
            }
            // Otherwise if it failed...
            else
                // Return the failed response
                return new ApiResponse<RegisterResultApiModel>
                {
                    // Aggregate all errors into a single error string
                    ErrorMessage = result.Errors.AggregateErrors()
                };
        }

        /// <summary>
        /// Logs in a user using token-based authentication
        /// </summary>
        /// <returns>Returns the result of the login request</returns>
        [AllowAnonymous]
        [Route(ApiRoutes.Login)]
        public async Task<ApiResponse<UserProfileDetailsApiModel>> LogInAsync([FromBody]LoginCredentialsApiModel loginCredentials)
        {
            // TODO: Localize all strings
            // The message when we fail to login
            var invalidErrorMessage = "Invalid username or password";

            // The error response for a failed login
            var errorResponse = new ApiResponse<UserProfileDetailsApiModel>
            {
                // Set error message
                ErrorMessage = invalidErrorMessage
            };

            // Make sure we have a user name
            if (loginCredentials?.UsernameOrEmail == null || string.IsNullOrWhiteSpace(loginCredentials.UsernameOrEmail))
                // Return error message to user
                return errorResponse;

            // Validate if the user credentials are correct...

            // Is it an email?
            var isEmail = loginCredentials.UsernameOrEmail.Contains("@");

            // Get the user details
            var user = isEmail ? 
                // Find by email
                await mUserManager.FindByEmailAsync(loginCredentials.UsernameOrEmail) : 
                // Find by username
                await mUserManager.FindByNameAsync(loginCredentials.UsernameOrEmail);

            // If we failed to find a user...
            if (user == null)
                // Return error message to user
                return errorResponse;

            // If we got here we have a user...
            // Let's validate the password

            // Get if password is valid
            var isValidPassword = await mUserManager.CheckPasswordAsync(user, loginCredentials.Password);

            // If the password was wrong
            if (!isValidPassword)
                // Return error message to user
                return errorResponse;

            // If we get here, we are valid and the user passed the correct login details

            // Get username
            var username = user.UserName;

            // Return token to user
            return new ApiResponse<UserProfileDetailsApiModel>
            {
                // Pass back the user details and the token
                Response = new UserProfileDetailsApiModel
                {
                    Id = user.Id,
                    FirstName = user.FirstName,
                    LastName = user.LastName,
                    Email = user.Email,
                    Username = user.UserName,
                    Token = user.GenerateJwtToken(),
                    ClientID = user.ClientID,
                    ClientShortName = user.ClientShortName,
                    CostHierarchyID = user.CostHierarchyID,
                    CostHierarchyShortName = user.CostHierarchyShortName
                }
            };
        }

        [AllowAnonymous]
        [Route(ApiRoutes.VerifyEmail)]
        [HttpGet]
        public async Task<ActionResult> VerifyEmailAsync(string userId, string emailToken)
        {
            // Get the user
            var user = await mUserManager.FindByIdAsync(userId);

            // If the user is null
            if (user == null)
                // TODO: Nice UI
                return Content("User not found");

            // If we have the user...

            // Verify the email token
            var result = await mUserManager.ConfirmEmailAsync(user, emailToken);

            // If succeeded...
            if (result.Succeeded)
                // TODO: Nice UI
                return Content("Email Verified :)");

            // TODO: Nice UI
            return Content("Invalid Email Verification Token :(");
        }

        #endregion

        #region User Profile

        /// <summary>
        /// Returns the users profile details based on the authenticated user
        /// </summary>
        /// <returns></returns>
        [Route(ApiRoutes.GetUserProfile)]
        public async Task<ApiResponse<UserProfileDetailsApiModel>> GetUserProfileAsync()
        {
            // Get user claims
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                // Return error
                return new ApiResponse<UserProfileDetailsApiModel>()
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            // Return token to user
            return new ApiResponse<UserProfileDetailsApiModel>
            {
                // Pass back the user details but no
                Response = new UserProfileDetailsApiModel
                {
                    FirstName = user.FirstName,
                    LastName = user.LastName,
                    Email = user.Email,
                    Username = user.UserName,
                    ClientID = user.ClientID,
                    CostHierarchyID = user.CostHierarchyID,
                    ClientShortName = user.ClientShortName,
                    CostHierarchyShortName = user.CostHierarchyShortName,
                    Id = user.Id
                }
            };
        }

        /// <summary>
        /// Attempts to update the users profile details
        /// </summary>
        /// <param name="model">The user profile details to update</param>
        /// <returns>
        ///     Returns successful response if the update was successful, 
        ///     otherwise returns the error reasons for the failure
        /// </returns>
        [Route(ApiRoutes.UpdateUserProfile)]
        public async Task<ApiResponse> UpdateUserProfileAsync([FromBody]UpdateUserProfileApiModel model)
        {
            #region Declare Variables

            // Make a list of empty errors
            var errors = new List<string>();

            // Keep track of email change
            var emailChanged = false;

            #endregion

            #region Get User

            // Get the current user
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                return new ApiResponse
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            #endregion

            #region Update Profile

            // If we have a first name...
            if (model.FirstName != null)
                // Update the profile details
                user.FirstName = model.FirstName;

            // If we have a last name...
            if (model.LastName != null)
                // Update the profile details
                user.LastName = model.LastName;

            // If we have a email...
            if (model.Email != null &&
                // And it is not the same...
                !string.Equals(model.Email.Replace(" ", ""), user.NormalizedEmail))
            {
                // Update the email
                user.Email = model.Email;

                // Un-verify the email
                user.EmailConfirmed = false;

                // Flag we have changed email
                emailChanged = true;
            }

            // If we have a username...
            if (model.Username != null)
                // Update the profile details
                user.UserName = model.Username;

            // If we have a Client assignment...
            if (model.ClientID != null)
                // Update the profile details
                user.ClientID = model.ClientID;

            // If we have a Cost Category assignment...
            if (model.CostHierarchyID != null)
                // Update the profile details
                user.CostHierarchyID = model.CostHierarchyID;

            // If we have a Cost Category assignment...
            if (model.ClientShortName != null)
                // Update the profile details
                user.ClientShortName = model.ClientShortName;

            // If we have a Cost Category assignment...
            if (model.CostHierarchyShortName != null)
                // Update the profile details
                user.CostHierarchyShortName = model.CostHierarchyShortName;

            #endregion

            #region Save Profile

            // Attempt to commit changes to data store
            var result = await mUserManager.UpdateAsync(user);

            // If successful, send out email verification
            if (result.Succeeded && emailChanged)
                // Send email verification
                await SendUserEmailVerificationAsync(user);

            #endregion

            #region Respond

            // If we were successful...
            if (result.Succeeded)
                // Return successful response
                return new ApiResponse();
            // Otherwise if it failed...
            else
                // Return the failed response
                return new ApiResponse
                {
                    ErrorMessage = result.Errors.AggregateErrors()
                };

            #endregion
        }

        /// <summary>
        /// Attempts to update the users password
        /// </summary>
        /// <param name="model">The user password details to update</param>
        /// <returns>
        ///     Returns successful response if the update was successful, 
        ///     otherwise returns the error reasons for the failure
        /// </returns>
        [Route(ApiRoutes.UpdateUserPassword)]
        public async Task<ApiResponse> UpdateUserPasswordAsync([FromBody]UpdateUserPasswordApiModel model)
        {
            #region Declare Variables

            // Make a list of empty errors
            var errors = new List<string>();

            #endregion

            #region Get User

            // Get the current user
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                return new ApiResponse
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            #endregion

            #region Update Password

            // Attempt to commit changes to data store
            var result = await mUserManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);

            #endregion

            #region Respond

            // If we were successful...
            if (result.Succeeded)
                // Return successful response
                return new ApiResponse();
            // Otherwise if it failed...
            else
                // Return the failed response
                return new ApiResponse
                {
                    ErrorMessage = result.Errors.AggregateErrors()
                };

            #endregion
        }

        #endregion

        #region Contacts

        /// <summary>
        /// Searches all users for any users that match the search credentials
        /// </summary>
        /// <param name="model">The search credentials</param>
        /// <returns>
        ///     Returns a list of found contact details if successful, 
        ///     otherwise returns the error reasons for the failure
        /// </returns>
        [Route(ApiRoutes.SearchUsers)]
        public async Task<ApiResponse<SearchUsersResultsApiModel>> SearchUsersAsync([FromBody]SearchUsersApiModel model)
        {
            #region Get User

            // Get the current user
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                return new ApiResponse<SearchUsersResultsApiModel>
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            #endregion

            #region Check Valid Search Credentials

            // Check if the user provided both a first and last name
            var firstOrLastNameMissing = string.IsNullOrEmpty(model?.FirstName) || string.IsNullOrEmpty(model?.LastName);

            // Check if enough details are provided for a search
            var notEnoughSearchDetails =
                // First and last name
                firstOrLastNameMissing &&
                // Username
                string.IsNullOrEmpty(model?.Username) &&
                // Phone number
                string.IsNullOrEmpty(model?.PhoneNumber) &&
                // Email
                string.IsNullOrEmpty(model?.Email);

            // If we don't have enough details for a search...
            if (notEnoughSearchDetails)
                // Return error
                return new ApiResponse<SearchUsersResultsApiModel>
                {
                    // TODO: Localization
                    ErrorMessage = "Please provide a first and last name, or an email, username or phone number"
                };

            #endregion

            #region Find Users

            // Create a found user variable
            var foundUser = default(ApplicationUser);

            // If we have a username...
            if (!string.IsNullOrEmpty(model.Username))
                // Find the user by username
                foundUser = await mUserManager.FindByNameAsync(model.Username);

            // If we have an email...
            if (foundUser == null && !string.IsNullOrEmpty(model.Email))
                // Find the user by email
                foundUser = await mUserManager.FindByEmailAsync(model.Email);

            // If we have a phone number...
            if (foundUser == null && !string.IsNullOrEmpty(model.PhoneNumber))
            {
                // Find the user by phone number
                foundUser = mUserManager.Users.FirstOrDefault(u => 
                                // Phone number is confirmed
                                u.PhoneNumberConfirmed &&
                                // Phone number must match exactly 
                                // including country code if provided
                                u.PhoneNumber == model.PhoneNumber);
            }

            // If we found a user...
            if (foundUser != null)
            {
                // Return that users details
                return new ApiResponse<SearchUsersResultsApiModel>
                {
                    Response = new SearchUsersResultsApiModel
                        {
                            new SearchUsersResultApiModel
                            {
                                Username = foundUser.UserName,
                                FirstName = foundUser.FirstName,
                                LastName = foundUser.LastName,

                            }
                        }
                };
            }

            // Create a new list of results
            var results = new SearchUsersResultsApiModel();

            // If we have a first and last name...
            if (!firstOrLastNameMissing)
            {
                // Search for users...
                var foundUsers = mUserManager.Users.Where(u =>
                                    // With the same first name
                                    u.FirstName == model.FirstName &&
                                    // And same last name
                                    u.LastName == model.LastName)
                                    // And for now, limit to 100 results
                                    // TODO: Add pagination
                                    .Take(100);

                // If we found any users...
                if (foundUsers.Any())
                {
                    // Add each users details
                    results.AddRange(foundUsers.Select(u => new SearchUsersResultApiModel
                    {
                        Username = u.UserName,
                        FirstName = u.FirstName,
                        LastName = u.LastName,

                    }));
                }
            }

            // Return the results
            return new ApiResponse<SearchUsersResultsApiModel>
            {
                Response = results
            };

            #endregion
        }


        #endregion

        #region Financials
        #region ReturnTransactions

        [Route(ApiRoutes.ReturnTransaction)]
        public async Task<ApiResponse> ReturnTransactionsAsync([FromBody] ParameterTransactionApiModel model)

        {
            #region Get User

            // Get the current user
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                return new ApiResponse
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            #endregion

            #region sql query

            var para = new SqlParameter[13];
            para[0] = new SqlParameter("@monthbeg", SqlDbType.Int);
            para[1] = new SqlParameter("@monthend", SqlDbType.Int);
            para[2] = new SqlParameter("@fClientID", SqlDbType.UniqueIdentifier);
            para[3] = new SqlParameter("@fCategoryID", SqlDbType.UniqueIdentifier);
            para[4] = new SqlParameter("@kBudgetID", SqlDbType.UniqueIdentifier);
            para[5] = new SqlParameter("@fPartyID", SqlDbType.UniqueIdentifier);
            para[6] = new SqlParameter("@fProjectID", SqlDbType.UniqueIdentifier);
            para[7] = new SqlParameter("@fPersonID", SqlDbType.UniqueIdentifier);
            para[8] = new SqlParameter("@fAssetID", SqlDbType.UniqueIdentifier);
            para[9] = new SqlParameter("@fAccountID", SqlDbType.UniqueIdentifier);
            para[10] = new SqlParameter("@isNotCategory", SqlDbType.Bit);
            para[11] = new SqlParameter("@isNotSupplier", SqlDbType.Bit);
            para[12] = new SqlParameter("@isNotAccount ", SqlDbType.Bit);

            para[0].Value = model.MonthStart;
            para[1].Value = model.MonthEnd;
            para[2].Value = !string.IsNullOrEmpty(model.Client) ? new Guid(model.Client) : (object)DBNull.Value;
            para[3].Value = !string.IsNullOrEmpty(model.Category) ? new Guid(model.Category) : (object)DBNull.Value;
            para[4].Value = !string.IsNullOrEmpty(model.Budget) ? new Guid(model.Budget) : (object)DBNull.Value;
            para[5].Value = !string.IsNullOrEmpty(model.Party) ? new Guid(model.Party) : (object)DBNull.Value;
            para[6].Value = !string.IsNullOrEmpty(model.Project) ? new Guid(model.Project) : (object)DBNull.Value;
            para[7].Value = !string.IsNullOrEmpty(model.Person) ? new Guid(model.Person) : (object)DBNull.Value;
            para[8].Value = !string.IsNullOrEmpty(model.Asset) ? new Guid(model.Asset) : (object)DBNull.Value;
            para[9].Value = !string.IsNullOrEmpty(model.Account) ? new Guid(model.Account) : (object)DBNull.Value;
            para[10].Value = model.IsNotCategory;
            para[11].Value = model.IsNotSupplier;
            para[12].Value = model.IsNotAccount;


            var SqlString = "";
            if (model.Category == "")
            { SqlString = "EXEC [Finance].spDisplayActualDetails 	 @fClientID =  '" + model.Client + "' ,  @MonthBeg ='" + model.MonthStart.ToString() + "',  @MonthEnd = '" + model.MonthEnd.ToString() + "'"; }
            else
            //{ SqlString = "EXEC [Finance].spDisplayActualCategoryDetails 	 @fClientID =  '" + model.Client + "' ,  @MonthBeg ='" + model.MonthStart.ToString() + "',   @MonthEnd = '" + model.MonthEnd.ToString() +  "',  @KBudgetID = '" + model.Budget +  "',@fCategoryID = '" + model.Category +"'"; }
            { SqlString = "EXEC [Finance].spDisplayActualCategoryDetails1 	 @monthbeg,@monthend,@fClientID,@fCategoryID,@kBudgetID,@fPartyID,@fProjectID,@fPersonID,@fAssetID,@fAccountID,@isNotCategory,@isNotSupplier,@isNotAccount"; }
            try
            {
                // Try and run the task
                //var dataset = await GetDataSetAsync(SqlString);
                var dataset = await GetDataSetAsync(SqlString, para);
                var dt = dataset.Tables[0];
                var results = new TransactionResultListApiModel();
                //var results = billingPeriodResultListApiModel;


                foreach (DataRow row in dt.Rows)
                {
                    var u = new TransactionResultApiModel
                    {

                        Posted_Date = (DateTime)row[0],
                        Month = (int)row[1],
                        Description = row[2].ToString(),
                        TransAmount = (decimal)row[3],
                        ActualAmount = (decimal)row[4],
                        ShortName = row[5].ToString(),
                        KCategoryID = row[6].ToString().ToUpper(),
                        KFinActualID = row[7].ToString().ToUpper(),
                        KFinTranID = row[8].ToString().ToUpper(),
                        KPartyName = row[9].ToString(),
                        KPartyID = row[10].ToString().ToUpper(),
                        FCatSrchID = row[12].ToString().ToUpper(),
                        KHierarchyID = row[13].ToString().ToUpper(),
                        Notes = row[14].ToString(),
                        KAccountID = row[15].ToString().ToUpper(),
                        KAccountName = row[16].ToString(),

                        Units = (int)row[17],

                        KPersonID = row[18].ToString().ToUpper(),
                        KPersonName = row[19].ToString(),
                        KAssetID = row[20].ToString().ToUpper(),
                        KAssetName = row[21].ToString(),
                        KProjectID = row[22].ToString().ToUpper(),
                        KProjectName = row[23].ToString(),
                        IsDocLinked = (row[24] != DBNull.Value) ? (bool)row[24] : false,
                        KClientID = row[25].ToString().ToUpper(),
                    };
                    results.Add(u);

                }

                return new ApiResponse<TransactionResultListApiModel>
                {

                    Response = results
                };
                #endregion sql query


            }
            catch (Exception ex)
            {
                // Log error
                //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                // Throw it as normal
                throw;
            }

        }
        #endregion ReturnTransactions

        #region Budget
        #region ReturnBudgetsList

        [Route(ApiRoutes.ReturnBudgetsList)]
        public async Task<ApiResponse> ReturnBudgetsAsync([FromBody] BudgetPeriodResultApiModel model)

        {
            #region Get User

            // Get the current user
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                return new ApiResponse
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            #endregion

            #region sql query



            var SqlString = "SELECT * FROM [Finance].[FinBudget] (nolock)  WHERE  fHierarchyID =  '" + model.CostHierarchy + "' ORDER BY MonthStart DESC";
            ;
            try
            {
                // Try and run the task
                var dataset = await GetDataSetAsync(SqlString);
                var dt = dataset.Tables[0];
                var results = new BudgetPeriodResultListApiModel();
                //var results = billingPeriodResultListApiModel;


                foreach (DataRow row in dt.Rows)
                {
                    var u = new BudgetPeriodResultApiModel
                    {

                         KBudgetID =row[6].ToString().ToUpper(),
                         Name = row[5].ToString(),
                         MonthStart = (int)row[0],
                         MonthEnd = (int)row[1],
                         CostHierarchy =row[8].ToString().ToUpper(),

                    };
                    results.Add(u);

                }

                return new ApiResponse<BudgetPeriodResultListApiModel>
                {

                    Response = results
                };
                #endregion sql query


            }
            catch (Exception ex)
            {
                // Log error
                //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                // Throw it as normal
                throw;
            }

        }
        #endregion ReturnBudgetsList

        #region ReturnBudgetDetail

        [Route(ApiRoutes.ReturnBudgetDetail)]
        public async Task<ApiResponse> ReturnBudgetDetailAsync([FromBody] ParameterBudgetApiModel model)

        {
            #region Get User

            // Get the current user
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                return new ApiResponse
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            #endregion

            #region sql query

            var para = new SqlParameter[2];

            para[0] = new SqlParameter("@kCategoryID", SqlDbType.UniqueIdentifier);
            para[1] = new SqlParameter("@Month", SqlDbType.Int);


            para[0].Value = !string.IsNullOrEmpty(model.BudgetID) ? new Guid(model.BudgetID) : (object)DBNull.Value;
            para[1].Value = model.BMonth;

            var SqlString = "EXEC [Finance].[spReturnBudgetDetail] @fBudgetID = '" + model.BudgetID + "' ,@month = '" + model.BMonth +"' ,@IsExpenditureReturn = '" + model.IsExpenditureReturn + "'"; 
            ;
            try
            {
                // Try and run the task



                var dataset = await GetDataSetAsync(SqlString);
                var dt = dataset.Tables[0];
                var results = new BudgetResultListApiModel();
                //var results = billingPeriodResultListApiModel;


                foreach (DataRow row in dt.Rows)
                {
                    var u = new BudgetResultApiModel
                    {
                        KCategoryID = row[3].ToString().ToUpper(),
                        ShortName = row[14].ToString(),
                        ParentCategoryID = row[13].ToString().ToUpper(),
                        ParentShortName = row[15].ToString(),
                        Month = (int)row[0],
                        BudgetAmountTotal = (decimal)row[10],
                        BudgetAmountDescendants = (decimal)row[9],
                        BudgetAmount = (decimal)row[1],
                        ActualAmountTotal = (row[12] != DBNull.Value) ? (decimal)row[12] : 0M,
                        ActualAmountDescendants = (row[11] != DBNull.Value) ? (decimal)row[11] : 0M,
                        ActualAmount = (row[2] != DBNull.Value) ? (decimal)row[2]:0M,
                        Deviation = (row[12] != DBNull.Value) ? (decimal)row[12] : 0M - (decimal)row[10],
                        DeviationCum = (decimal)row[18],
                        BudgetTotCum = (decimal)row[16],
                        ActualTotCum = (decimal)row[17],
                        IsStockTracked = (row[19] != DBNull.Value) ? (bool)row[19] : false,
                    };
                    results.Add(u);

                }

                return new ApiResponse<BudgetResultListApiModel>
                {

                    Response = results
                };
                #endregion sql query


            }
            catch (Exception ex)
            {
                // Log error
                //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                // Throw it as normal
                throw;
            }

        }
        #endregion ReturnBudgetDetail

        # region BudgetElementAdjustment

        [Route(ApiRoutes.BudgetElementAdjustment)]
        public async Task<ApiResponse> BudgetElementAdjustmentAsync([FromBody] ParameterBudgetAdjustApiModel model)

        {
            #region Get User

            // Get the current user
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                return new ApiResponse
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            #endregion

            #region sql query


            var SqlString = "EXEC [Finance].[spBudgetAdjustment] @KBudgetID = '" + model.KBudgetID + "' ,@month = '" + model.Month  + "' ,@KCategoryID = '"+ model.KCategoryID + "' ,@IsMonth = '" + model.IsMonth + "' " +
                ",@BudgetAmount = '" + model.BudgetAmount + "' ,@BudgetAmountTotal = '" + model.BudgetAmountTotal + "' ,@BudgetAmountAdj = '" + model.BudgetAmountAdj + "' ,@BudgetAmountTotalAdj = '" + model.BudgetAmountTotalAdj + "'";


            try
            {
                // Try and run the task



                var dataset = await GetDataSetAsync(SqlString);
                var dt = dataset.Tables[0];
                var results = new BudgetResultListApiModel();
                foreach (DataRow row in dt.Rows)
                {
                    var u = new BudgetResultApiModel
                    {
                        KCategoryID = row[3].ToString().ToUpper(),
                        ShortName = row[12].ToString(),
                        ParentCategoryID = row[11].ToString().ToUpper(),
                        ParentShortName = row[13].ToString(),
                        Month = (int)row[0],
                        BudgetAmountTotal = (decimal)row[10],
                        BudgetAmountDescendants = (decimal)row[9],
                        BudgetAmount = (decimal)row[1],

                    };
                    results.Add(u);

                }

                return new ApiResponse<BudgetResultListApiModel>
                {

                    Response = results
                };


                #endregion sql query


            }
            catch (Exception ex)
            {
                // Log error
                //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                // Throw it as normal
                throw;
            }

        }
        #endregion BudgetElementAdjustment

        #endregion Budget

        #region BillingPeriods

        [Route(ApiRoutes.ReturnBillingPeriods)]
            public async Task<ApiResponse> ReturnBillingPeriodsAsync([FromBody] string model)

        {
            #region Get User

            // Get the current user
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                return new ApiResponse
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            #endregion

            #region sql query



            var SqlString = "EXEC [Services].[spGetBillingPeriods] 	 @fClientID =  '" + model + "'" ;
            ;
            try
            {
                // Try and run the task
                var dataset = await GetDataSetAsync(SqlString);
                var dt = dataset.Tables[0];
                var billingPeriodResultListApiModel = new BillingPeriodResultListApiModel();
                var results = billingPeriodResultListApiModel;


                foreach (DataRow row in dt.Rows)
                {
                    var u = new BillingPeriodResultApiModel
                    {
                        KBillingPeriodID = row[0].ToString(),
                        TimeStart = (DateTime)row[1],
                        FClientID = row[2].ToString(),
                        TimeEnd = (DateTime)row[3],


                    };
                    results.Add(u);

                }

                return new ApiResponse<BillingPeriodResultListApiModel>
                {

                    Response = results
                };
            #endregion sql query


            }
            catch (Exception ex)
            {
                // Log error
                //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                // Throw it as normal
                throw;
            }




        }

        #endregion BillingPeriods

        #region RootPerClientAndType
        
        [Route(ApiRoutes.ReturnRootPerClientAndType)]
        //public async Task<ApiResponse> ReturnRootPerClientAndTypeAsync([FromBody] ParameterGenericRootApiModel model)

        //{
        //    #region Get User

        //    // Get the current user
        //    var user = await mUserManager.GetUserAsync(HttpContext.User);

        //    // If we have no user...
        //    if (user == null)
        //        return new ApiResponse
        //        {
        //            // TODO: Localization
        //            ErrorMessage = "User not found"
        //        };

        //    #endregion

        //    #region sql query



        //    var SqlString = "EXEC [Admin].[spGetHierarchyRootsPerClientAndType] 	 @fClientID =  '" + model.ClientID + "',@fHierarchyTypeID = '" + model.HierarchyTypeID + "'"; ;
        //    ;
        //    try
        //    {
        //        // Try and run the task
        //        var dataset = await GetDataSetAsync(SqlString);
        //        var dt = dataset.Tables[0];
        //        //var costHierarchyResultListApiModel = new CostHierarchyResultListApiModel();
        //        //var results = costHierarchyResultListApiModel;


        //        //foreach (DataRow row in dt.Rows)
        //        //{
        //        //    var u = new CostHierarchyResultApiModel
        //        //    {
        //        //        KCategoryID = row[2].ToString(),
        //        //        ShortName = row[0].ToString(),
        //        //        //FClientID = row[2].ToString(),



        //        //    };
        //        //    results.Add(u);

        //        //}

        //        //return new ApiResponse<CostHierarchyResultListApiModel>
        //        {

        //            //Response = results
        //        };
        //        #endregion sql query


        //    }
        //    catch (Exception ex)
        //    {
        //        // Log error
        //        //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

        //        // Throw it as normal
        //        throw;
        //    }




        //}

        #endregion RootPerClientAndType

        #region PersistClassification
        [Route(ApiRoutes.PersistClassification)]
        /// <summary>
        /// Persist hierarchy changes made on front end
        /// </summary>
        /// <param name="mPersist"></param>
        /// <returns></returns>
        public async Task<ApiResponse<TransactionResultListApiModel>> PersistClassificationAsync([FromBody] TransactionResultListApiModel mPersist)

        {
            #region Get User

            // Get the current user
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                return new ApiResponse<TransactionResultListApiModel>
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            #endregion //Get User   
            var results = mPersist.OrderBy(x => x.KFinActualID).ToList();




            var para = new SqlParameter[25];
            para[0] = new SqlParameter("@ShortName", SqlDbType.NVarChar);
            para[1] = new SqlParameter("@Description", SqlDbType.NVarChar);
            para[2] = new SqlParameter("@kCategoryID", SqlDbType.UniqueIdentifier);
            para[3] = new SqlParameter("@kFinActualID", SqlDbType.UniqueIdentifier);
            para[4] = new SqlParameter("@kFinTranID", SqlDbType.UniqueIdentifier);
            para[5] = new SqlParameter("@DateEffective", SqlDbType.DateTime);
            para[6] = new SqlParameter("@TransAmount", SqlDbType.Decimal);
            para[7] = new SqlParameter("@ActualAmount", SqlDbType.Decimal);
            para[8] = new SqlParameter("@Posted_Date", SqlDbType.DateTime);
            para[9] = new SqlParameter("@kClientID", SqlDbType.UniqueIdentifier);
            para[10] = new SqlParameter("@kHierarchyID", SqlDbType.UniqueIdentifier);
            para[11] = new SqlParameter("@Month", SqlDbType.Int);
            para[12] = new SqlParameter("@PartyName", SqlDbType.NVarChar);
            para[13] = new SqlParameter("@kPartyID", SqlDbType.UniqueIdentifier);
            para[14] = new SqlParameter("@fCatSrchID", SqlDbType.UniqueIdentifier);
            para[15] = new SqlParameter("@Notes", SqlDbType.NVarChar);
            para[16] = new SqlParameter("@kAccountID", SqlDbType.UniqueIdentifier);
            para[17] = new SqlParameter("@kAccountName", SqlDbType.NVarChar);
            para[18] = new SqlParameter("@Units", SqlDbType.Int);
            para[19] = new SqlParameter("@PersonName", SqlDbType.NVarChar);
            para[20] = new SqlParameter("@kPersonID", SqlDbType.UniqueIdentifier);
            para[21] = new SqlParameter("@AssetName", SqlDbType.NVarChar);
            para[22] = new SqlParameter("@kAssetID", SqlDbType.UniqueIdentifier);
            para[23] = new SqlParameter("@ProjectName", SqlDbType.NVarChar);
            para[24] = new SqlParameter("@kProjectID", SqlDbType.UniqueIdentifier);

            //var SqlString = "INSERT INTO [Admin].[HierarchyGeneric]  (ShortName,Description,kCategoryID,ParentCategoryID,fIconID,DateEffective,DateDiscontinued,fChangeID,isUnderReview,isNewElement)" +// ) " +
            //    "VALUES (@ShortName,@Description,@kCategoryID,@ParentCategoryID,@fIconID,@DateEffective,@DateDiscontinued,@fChangeID,@isUnderReview,@isNewElement)";//)";

            var SqlString1 = "UPDATE [Finance].[FinTran] SET fPartyID = @kPartyID WHERE kFinTranID = @kFinTranID";
            //If elements are to be added, insert into backend
            results = mPersist.Where(x => x.ChangeType == "a").OrderBy(x => x.KFinActualID).ThenBy(x => x.KCategoryID).ThenByDescending(x => Math.Abs(x.ActualAmount)).ToList();//
            var SqlString2 = "";
            var SqlString = "";
            if (results.Count > 0)


            {
                foreach (var row in results)
                {
                    para[0].Value = row.ShortName;
                    para[1].Value = row.Description.Replace("'", "''");
                    para[2].Value = !string.IsNullOrEmpty(row.KCategoryID) ? new Guid(row.KCategoryID) : (object)DBNull.Value;
                    para[3].Value = new Guid(row.KFinActualID);
                    para[4].Value = new Guid(row.KFinTranID);
                    para[5].Value = row.DateEffective;
                    para[6].Value = Convert.ToDecimal(row.TransAmount);
                    para[7].Value = Convert.ToDecimal(row.ActualAmount);
                    para[8].Value = row.Posted_Date;
                    para[9].Value = new Guid(row.KClientID);
                    para[10].Value = new Guid(row.KHierarchyID);
                    para[11].Value = row.Month;
                    para[12].Value = row.KPartyName??"";
                    para[13].Value = !string.IsNullOrEmpty(row.KPartyID) ? new Guid(row.KPartyID) : (object)DBNull.Value;
                    para[14].Value = !string.IsNullOrEmpty(row.FCatSrchID) ? new Guid(row.FCatSrchID) : (object)DBNull.Value;
                    para[15].Value = row.Notes ?? "";
                    para[16].Value = !string.IsNullOrEmpty(row.KAccountID) ? new Guid(row.KAccountID) : (object)DBNull.Value;
                    para[17].Value = row.KAccountName??"";
                    para[18].Value = row.Units;
                    para[19].Value = row.KPersonName ?? "";
                    para[20].Value = !string.IsNullOrEmpty(row.KPersonID) ? new Guid(row.KPersonID) : (object)DBNull.Value;
                    para[21].Value = row.KAssetName ?? "";
                    para[22].Value = !string.IsNullOrEmpty(row.KAssetID) ? new Guid(row.KAssetID) : (object)DBNull.Value;
                    para[23].Value = row.KProjectName ?? "";
                    para[24].Value = !string.IsNullOrEmpty(row.KProjectID) ? new Guid(row.KProjectID) : (object)DBNull.Value;


                    SqlString2 = "EXEC [Finance].[spManageCategorySearch] @kClientID = '" + para[9].Value + "' , @HierarchyID = '" + para[10].Value + "', @fPartyID = '" + para[13].Value + "' ,@fCatSrchID = '" + para[14].Value + "' ,@Description = '" + para[1].Value +  "' ,@month = '" + para[11].Value + "'";
                    SqlString = "EXEC [Finance].[spAddTransactionAllocation] @ActualAmount ,@TransAmount ,@kFinActualID ,@kFinTranID,@kCategoryID,@kClientID,@kHierarchyID ,@Month ,@kPartyID ,@fCatSrchID,@Notes ,@kAccountId ,@Description ,@Posted_Date,@Units,@kAssetId,@kPersonId,@kProjectId";
                    //SqlString = "EXEC [Finance].[spAddTransactionAllocation] @ActualAmount = '" + para[7].Value + "',@kFinActualID = '" + para[3].Value + "',@kFinTranID = '" + para[4].Value +
                    //    "',@kCategoryID = '" + para[2].Value + "',@kClientID = '" + para[9].Value + "',@kHierarchyID = '" + para[10].Value + "',@Month = '" + para[11].Value + "',@kPartyID = '" + para[13].Value +
                    //    "' ,@fCatSrchID = '" + para[14].Value + "',@Notes = '" + para[15].Value + "',@kAccountId = '" + para[16].Value + "' ,@Description = '" + para[1].Value + "' ,@PostedDate = '" + para[8].Value + "'";
                    try
                    {
                        // Try and run the task
                        _ = await ExecuteAsync(SqlString, para);
                        //_ = await ExecuteAsync(SqlString1, para);
                        if (row.IsTemplate)
                        {
                            _ = await ExecuteAsync(SqlString2, para); ;
                        }
                    }
                    catch (Exception ex)
                    {
                        // Log error
                        //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                        // Throw it as normal
                        throw;
                    }

                }
            }



            SqlString = "UPDATE [Finance].[FinActual] SET ActualAmount =@ActualAmount,fCategoryID = @kCategoryID,fPartyID = @kPartyID,fCatSrchID = @fCatSrchID, isFinal =1,Notes = @Notes,fAccountID = @kAccountID ," +
                "Units = @Units,fProjectID = @kProjectID,fAssetID = @kAssetID,fPersonID = @kPersonID WHERE kFinActualID = @kFinActualID";
            SqlString1 = "UPDATE [Finance].[FinTran] SET fPartyID = @kPartyID,Description = @Description ,[Posted Date] = @Posted_Date ,fAccountID = @kAccountID WHERE kFinTranID = @kFinTranID";

            //If elements are to be updated, insert into backend
            results = mPersist.Where(x => x.ChangeType == "c").OrderBy(x => x.KFinActualID).ToList();//
            if (results.Count > 0)

            {
                foreach (var row in results)
                {
                    para[0].Value = row.ShortName;
                    para[1].Value = row.Description.Replace("'","''");
                    para[2].Value = !string.IsNullOrEmpty(row.KCategoryID) ? new Guid(row.KCategoryID) : (object)DBNull.Value;
                    para[3].Value = new Guid(row.KFinActualID);
                    para[4].Value = new Guid(row.KFinTranID);
                    para[5].Value = row.DateEffective;
                    para[6].Value = Convert.ToDecimal(row.TransAmount);
                    para[7].Value = Convert.ToDecimal(row.ActualAmount);
                    para[8].Value = row.Posted_Date;
                    para[9].Value = new Guid(row.KClientID);
                    para[10].Value = new Guid(row.KHierarchyID);
                    para[11].Value = row.Month;
                    para[12].Value = row.KPartyName ?? "";
                    para[13].Value = !string.IsNullOrEmpty(row.KPartyID) ? new Guid(row.KPartyID) : (object)DBNull.Value;
                    para[14].Value = !string.IsNullOrEmpty(row.FCatSrchID) ? new Guid(row.FCatSrchID) : Guid.NewGuid();
                    para[15].Value = row.Notes ?? "";
                    para[16].Value = !string.IsNullOrEmpty(row.KAccountID) ? new Guid(row.KAccountID) : (object)DBNull.Value;
                    para[17].Value = row.KAccountName ?? "";
                    para[18].Value = row.Units;
                    para[19].Value = row.KPersonName ?? "";
                    para[20].Value = !string.IsNullOrEmpty(row.KPersonID) ? new Guid(row.KPersonID) : (object)DBNull.Value;
                    para[21].Value = row.KAssetName ?? "";
                    para[22].Value = !string.IsNullOrEmpty(row.KAssetID) ? new Guid(row.KAssetID) : (object)DBNull.Value;
                    para[23].Value = row.KProjectName ?? "";
                    para[24].Value = !string.IsNullOrEmpty(row.KProjectID) ? new Guid(row.KProjectID) : (object)DBNull.Value;



                    SqlString2 = "EXEC [Finance].[spManageCategorySearch] @kClientID = '" + para[9].Value + "' , @kHierarchyID = '" + para[10].Value + "', @kCategoryID = '" + para[2].Value + "',@kPartyID = '" + para[13].Value + "' ,@fCatSrchID = '" + para[14].Value + "' ,@Description = '" + para[1].Value + "' ,@month = '" + para[11].Value + "'";

                    try

                    {
                        // Try and run the task
                        _ = await ExecuteAsync(SqlString, para);
                        //if (Convert.ToDecimal(row.ActualAmount)<0)
                        //{
                        _ = await ExecuteAsync(SqlString1, para);
                        //}
                        if (row.IsTemplate)
                        {
                            _ = await GetDataSetAsync(SqlString2);
                        }

                    }
                    catch (Exception ex)
                    {
                        // Log error
                        //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                        // Throw it as normal
                        throw;
                    }


                }
            }


            //If elements are to be deleted, find and remove
            results = mPersist.Where(x => x.ChangeType == "m").OrderBy(x => x.KFinActualID).ToList();////
            if (results.Count == 2)

            {

                SqlString = "EXEC [Finance].[spMergeTransactions]  @TargetTransaction = '" + ((TransactionResultApiModel)mPersist[0]).KFinTranID + "', @CostHierarchy = '" + ((TransactionResultApiModel)mPersist[0]).KHierarchyID + "',@SourceTransaction = '" + ((TransactionResultApiModel)mPersist[1]).KFinTranID + "'";
                try
                {
                    _ = await GetDataSetAsync(SqlString);
                }
                catch (Exception)
                {

                    throw;
                }
            }
            //If elements are to be deleted, find and remove

            SqlString = SqlString = "Delete from [Finance].[FinActual]  WHERE kFinActualID = @kFinActualID"; 

            results = mPersist.Where(x => x.ChangeType == "d").OrderBy(x => x.KFinActualID).ToList();////
            if (results.Count > 0)

            {
                foreach (var row in results)
                {
                    para[0].Value = row.ShortName;
                    para[1].Value = row.Description;
                    para[2].Value = !string.IsNullOrEmpty(row.KCategoryID) ? new Guid(row.KCategoryID) : (object)DBNull.Value;
                    para[3].Value = new Guid(row.KFinActualID);
                    para[4].Value = new Guid(row.KFinTranID);
                    para[5].Value = row.DateEffective;
                    para[6].Value = Convert.ToDecimal(row.TransAmount);
                    para[7].Value = Convert.ToDecimal(row.ActualAmount);
                    para[8].Value = row.Posted_Date;
                    para[9].Value = new Guid(row.KClientID);
                    para[10].Value = new Guid(row.KHierarchyID);
                    para[11].Value = row.Month;
                    para[12].Value = row.KPartyName ?? "";
                    para[13].Value = !string.IsNullOrEmpty(row.KPartyID) ? new Guid(row.KPartyID) : (object)DBNull.Value;
                    para[14].Value = !string.IsNullOrEmpty(row.FCatSrchID) ? new Guid(row.FCatSrchID) : Guid.NewGuid();
                    para[15].Value = row.Notes ?? "";
                    para[16].Value = !string.IsNullOrEmpty(row.KAccountID) ? new Guid(row.KAccountID) : (object)DBNull.Value;
                    para[17].Value = row.KAccountName ?? "";
                    para[18].Value = row.Units;
                    para[19].Value = row.KPersonName ?? "";
                    para[20].Value = !string.IsNullOrEmpty(row.KPersonID) ? new Guid(row.KPersonID) : (object)DBNull.Value;
                    para[21].Value = row.KAssetName ?? "";
                    para[22].Value = !string.IsNullOrEmpty(row.KAssetID) ? new Guid(row.KAssetID) : (object)DBNull.Value;
                    para[23].Value = row.KProjectName ?? "";
                    para[24].Value = !string.IsNullOrEmpty(row.KProjectID) ? new Guid(row.KProjectID) : (object)DBNull.Value;
                    try

                    {
                        // Try and run the task
                        _ = await ExecuteAsync(SqlString, para);

                    }
                    catch (Exception ex)
                    {
                        // Log error
                        //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                        // Throw it as normal
                        throw;
                    }
                }
            }


            #region sql query




            return new ApiResponse<TransactionResultListApiModel>
            {
                //Response = results
            };
            #endregion //sql query

        }

        #endregion

        //#region AddDocument

        //[Route(ApiRoutes.AddDocument)]
        //public async Task<ApiResponse> AddDocumentAsync([FromBody] DocDataResultListApiModel model)

        //{
        //    #region Get User

        //    // Get the current user
        //    var user = await mUserManager.GetUserAsync(HttpContext.User);

        //    // If we have no user...
        //    if (user == null)
        //        return new ApiResponse
        //        {
        //            // TODO: Localization
        //            ErrorMessage = "User not found"
        //        };

        //    #endregion

        //    #region AddDocToFileShare



        //    ;
        //    try
        //    {
        //        var newdocs = model.Where(x => x.IsNew).ToList();
        //        foreach (var doc in newdocs)
        //        {
        //            try
        //            {
        //                var path = Configuration["FileShare"];
        //                var fileName = doc.DocName;
        //                fileName = path + fileName;

        //                using (var fs = new FileStream(fileName, FileMode.Create, FileAccess.Write))
        //                {
        //                    fs.Write(doc.DocImage, 0, doc.DocImage.Length);
        //                                      //return true;
        //                }
        //                var SqlString = "INSERT INTO [Finance].[TransactionDocument]  (fTransactionID,fChangeID,kDocumentID,DocName,DocDescription,DateEffective)" +// ) " +

        //                                "VALUES ('"+doc.FFintranID+"',NULL,'"+doc.KDocID+"','"+doc.DocName.Replace("'", "''") + "','"+doc.DocDescription.Replace("'", "''") + "',Getdate())";
        //                _ = await ExecuteAsync(SqlString);
        //            }
        //            catch (Exception)
        //            {

        //                throw;
        //            }

        //        }
        //        var remdocs = model.Where(x => x.IsRemove).ToList();
        //        foreach (var doc in remdocs)
        //        {
        //            try
        //            {

        //                var SqlString = "UPDATE [Finance].[TransactionDocument]  SET fTransactionID = '00000000-0000-0000-0000-000000000000'  WHERE fTransactionID = '" + doc.FFintranID + "'AND kDocumentID = '" + doc.KDocID + "'" ;
        //                _ = await ExecuteAsync(SqlString);
        //            }
        //            catch (Exception)
        //            {

        //                throw;
        //            }

        //        }

        //    }
        //    catch (Exception ex)
        //    {
        //        // Log error
        //        //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

        //        // Throw it as normal
        //        throw;
        //    }
        //    return new ApiResponse<DocDataResultApiModel>
        //    {
        //        //Response = results
        //    };
        //}

        //    #endregion AddDocToFileShare
        //    #endregion AddDocument
        #region AddDocument_new
        [Route(ApiRoutes.AddDocument)]
        public async Task<ApiResponse> AddDocumentAsync([FromBody] DocDataResultListApiModel model)
        {
            if (model == null)
            {
                // Inspect ModelState errors to see why deserialization failed
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage + " " + e.Exception?.Message);

                return new ApiResponse { ErrorMessage = string.Join("; ", errors) };
            }

            var user = await mUserManager.GetUserAsync(HttpContext.User);

            if (user == null)
                return new ApiResponse
                {
                    ErrorMessage = "User not found"
                };

            try
            {
                var newdocs = model.Where(x => x.Model.IsNew).ToList();
                foreach (var doc in newdocs)
                {
                    try
                    {
                        // 1. Prepare metadata pointing to your shared folder ID with a unique filename (KDocID)
                        var fileMetadata = new Google.Apis.Drive.v3.Data.File()
                        {
                            Name = doc.Model.DocName, // Ensures a globally unique name in the folder
                            Parents = new List<string> { "1-K2iH4jctLdAgnxENn7r385-NU3i4DlL" }
                        };

                        using (var memoryStream = new MemoryStream(doc.Model.DocImage))
                        {
                            // 2. Create the new file directly—quota is charged to your personal user account!
                            var request = mGoogleDriveService.DriveClient.Files.Create(
                                fileMetadata,
                                memoryStream,
                                "application/octet-stream"
                            );
                            request.Fields = "id";
                            request.SupportsAllDrives = true;
                            var uploadResult = await request.UploadAsync();

                            if (uploadResult.Status == Google.Apis.Upload.UploadStatus.Failed)
                            {
                                throw new Exception($"Google Drive upload failed for {doc.Model.DocName}: {uploadResult.Exception?.Message}");
                            }
                        }

                        // 3. Record entry in SQL database
                        var SqlString = "INSERT INTO [Finance].[TransactionDocument] (fTransactionID, fChangeID, kDocumentID, DocName, DocDescription, DateEffective) " +
                                        "VALUES ('" + doc.Model.FFintranID + "', NULL, '" + doc.Model.KDocID + "', '" + doc.Model.DocName.Replace("'", "''") + "', '" + doc.Model.DocDescription.Replace("'", "''") + "', GETDATE())";
                        _ = await ExecuteAsync(SqlString);
                    }
                    catch (Exception)
                    {
                        throw;
                    }
                }
                var remdocs = model.Where(x => x.IsRemove).ToList();
                foreach (var doc in remdocs)
                {
                    try
                    {
                        var SqlString = "UPDATE [Finance].[TransactionDocument] SET fTransactionID = '00000000-0000-0000-0000-000000000000' WHERE fTransactionID = '" + doc.Model.FFintranID + "' AND kDocumentID = '" + doc.Model.KDocID + "'";
                        _ = await ExecuteAsync(SqlString);
                    }
                    catch (Exception)
                    {
                        throw;
                    }
                }
            }
            catch (Exception ex)
            {
                throw;
            }

            return new ApiResponse<DocDataResultApiModel>();
        }
        #endregion AddDocument_new

        #region ReturnDocument

        [Route(ApiRoutes.ReturnDocument)]
        public async Task<ApiResponse> ReturnDocumentAsync([FromBody] string model)

        {
            #region Get User

            // Get the current user
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                return new ApiResponse
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            #endregion Get User

            #region ReturnDocFromFileShare


            #region sql query



            var SqlString = "SELECT [fTransactionID],[kDocumentID],[DocName],[DocDescription] FROM[Finance].[TransactionDocument](NOLOCK) WHERE[fTransactionID] = '" + model + "'";
            try
            {
                // Try and run the task
                var dataset = await GetDataSetAsync(SqlString);
                var dt = dataset.Tables[0];
                var results = new DocDataResultListApiModel();
                var path = Configuration["FileShare"];
                var fileName = "";
                //var results = billingPeriodResultListApiModel;


                //foreach (DataRow row in dt.Rows)
                //{
                //    var u = new DocDataResultApiModel(new DocDataModel
                //    {
                //        FFintranID = row[0].ToString(),
                //        KDocID = row[1].ToString(),
                //        DocName = row[2].ToString(),
                //        DocDescription = row[3].ToString()
                //    });

                //    // Safely combine path and filename
                //    fileName = Path.Combine(path ?? string.Empty, u.Model.DocName);

                //    if (System.IO.File.Exists(fileName))
                //    {
                //        using (var stream = new System.IO.FileStream(fileName, FileMode.Open, FileAccess.Read))
                //        {
                //            using (var reader = new BinaryReader(stream))
                //            {
                //                u.Model.DocImage = reader.ReadBytes((int)stream.Length);
                //            }
                //        }
                //    }

                //    results.Add(u);
                //}

                //-------------------------------------------------------------------------------------------------------------

                foreach (DataRow row in dt.Rows)
                {
                    var u = new DocDataResultApiModel(new DocDataModel
                    {
                        FFintranID = row[0].ToString(),
                        KDocID = row[1].ToString(),
                        DocName = row[2].ToString(),
                        DocDescription = row[3].ToString()
                    });

                    try
                    {
                        // Call your GoogleDriveService method
                        var (fileStream, mimeType) = await mGoogleDriveService.DownloadFileByNameAsync(u.Model.DocName);
                        //var (fileStream, mimeType) = await mGoogleDriveService.DownloadFileByNameAsync("67f3f577-1a9b-4fa2-a8a9-3921b24c9a98.jpg");

                        using (fileStream)
                        {
                            using (var memoryStream = new MemoryStream())
                            {
                                await fileStream.CopyToAsync(memoryStream);
                                u.Model.DocImage = memoryStream.ToArray();
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Failed to download {u.Model.DocName} from Google Drive: {ex.Message}");
                    }

                    results.Add(u);
                }

                //---------------------------------------------------------
                return new ApiResponse<DocDataResultListApiModel>
                {
                    Response = results
                };
            }


            catch (Exception ex)
            {
                // Log error
                //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                // Throw it as normal
                throw;
            }


        }
        #endregion sql query
        #endregion ReturnDocFromFileShare

        #endregion ReturnDocument

        //#region ReturnDocument_new
        //[Route(ApiRoutes.ReturnDocument)]
        //public async Task<ApiResponse> ReturnDocumentAsync([FromBody] string model)
        //{
        //    #region Get User

        //    // Get the current user
        //    var user = await mUserManager.GetUserAsync(HttpContext.User);

        //    // If we have no user...
        //    if (user == null)
        //        return new ApiResponse
        //        {
        //            // TODO: Localization
        //            ErrorMessage = "User not found"
        //        };

        //    #endregion Get User

        //    #region ReturnDocFromGoogleDrive

        //    var SqlString = "SELECT [fTransactionID],[kDocumentID],[DocName],[DocDescription] FROM [Finance].[TransactionDocument] (NOLOCK) WHERE [fTransactionID] = '" + model + "'";

        //    try
        //    {
        //        // Run SQL query to get document metadata records
        //        var dataset = await GetDataSetAsync(SqlString);
        //        var dt = dataset.Tables[0];
        //        var results = new DocDataResultListApiModel();

        //        foreach (DataRow row in dt.Rows)
        //        {
        //            var u = new DocDataResultApiModel
        //            {
        //                FFintranID = row[0].ToString(),
        //                KDocID = row[1].ToString(),
        //                DocName = row[2].ToString(),
        //                DocDescription = row[3].ToString(),
        //            };

        //            // Search Google Drive for the file matching the document name
        //            var listRequest = mGoogleDriveService.DriveClient.Files.List();
        //            listRequest.Q = $"name = '{u.DocName}' and trashed = false";
        //            listRequest.Fields = "files(id, name)";
        //            var listResult = await listRequest.ExecuteAsync();

        //            var driveFile = listResult.Files.FirstOrDefault();

        //            if (driveFile != null)
        //            {
        //                // Download file content directly into a MemoryStream byte array
        //                using (var memoryStream = new MemoryStream())
        //                {
        //                    var getRequest = mGoogleDriveService.DriveClient.Files.Get(driveFile.Id);
        //                    await getRequest.DownloadAsync(memoryStream);
        //                    u.DocImage = memoryStream.ToArray();
        //                }
        //            }
        //            else
        //            {
        //                // Handle case where file is missing from Google Drive
        //                u.DocImage = new byte[0];
        //            }

        //            results.Add(u);
        //        }

        //        return new ApiResponse<DocDataResultListApiModel>
        //        {
        //            Response = results
        //        };
        //    }
        //    catch (Exception ex)
        //    {
        //        // Log error
        //        //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

        //        // Throw it as normal
        //        throw;
        //    }

        //    #endregion ReturnDocFromGoogleDrive
        //}
        //#endregion ReturnDocument_new

        #region StockHolding
        #region ReturnSOH

        [Route(ApiRoutes.ReturnSOH)]
        public async Task<ApiResponse> ReturnSOHAsync([FromBody] StockHoldingApiModel model)

        {
            #region Get User

            // Get the current user
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                return new ApiResponse
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            #endregion

            #region sql query



            var SqlString = "EXEC [Finance].[spReturnStockHolding] @fCategoryID  =  '" + model.FCategoryID + "'";
            ;
            try
            {
                // Try and run the task
                var dataset = await GetDataSetAsync(SqlString);
                var dt = dataset.Tables[0];

                var u = new StockHoldingApiModel();


                foreach (DataRow row in dt.Rows)
                {
                    u = new StockHoldingApiModel
                    {
                        FCategoryID = row[0].ToString().ToUpper(),
                        SOH = (int)row[1],
                        DateOfTransaction = (DateTime)row[2],
                    };


                }

                return new ApiResponse<StockHoldingApiModel>
                {

                    Response = u
                };
                #endregion sql query


            }
            catch (Exception ex)
            {
                // Log error
                //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                // Throw it as normal
                throw;
            }

        }
        #endregion ReturnSOH

         #region UpdateSOH

        [Route(ApiRoutes.UpdateSOH)]
        public async Task<ApiResponse> UpdateSOHAsync([FromBody] StockHoldingApiModel model)

        {
            #region Get User

            // Get the current user
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                return new ApiResponse
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            #endregion

            #region sql query



            var SqlString = "EXEC [Finance].[spUpdateStockHolding] @fCategoryID  =  '" + model.FCategoryID + "',@SOH =" + model.SOH ;
            ;
            try
            {
                _ = await ExecuteAsync(SqlString);

                return new ApiResponse();
             #endregion sql query


            }
            catch (Exception ex)
            {
                // Log error
                //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                // Throw it as normal
                throw;
            }

        }
        #endregion UpdateSOH

        #endregion StockHolding

        #region Investments
        #region ReturnInvestmentValue

        [Route(ApiRoutes.ReturnInvestmentValue)]
        public async Task<ApiResponse> ReturnInvestmentValueAsync([FromBody] ParameterBudgetApiModel model)

        {
            #region Get User

            // Get the current user
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                return new ApiResponse
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            #endregion

            #region sql query

            var para = new SqlParameter[2];

            para[0] = new SqlParameter("@kCategoryID", SqlDbType.UniqueIdentifier);
            para[1] = new SqlParameter("@Month", SqlDbType.Int);


            para[0].Value = !string.IsNullOrEmpty(model.BudgetID) ? new Guid(model.BudgetID) : (object)DBNull.Value;
            para[1].Value = model.BMonth;

            var SqlString = "EXEC [Finance].[spReturnBudgetDetail] @fBudgetID = '" + model.BudgetID + "' ,@month = '" + model.BMonth + "' ,@IsExpenditureReturn = '" + model.IsExpenditureReturn + "'";
            ;
            try
            {
                // Try and run the task



                var dataset = await GetDataSetAsync(SqlString);
                var dt = dataset.Tables[0];
                var results = new BudgetResultListApiModel();
                //var results = billingPeriodResultListApiModel;


                foreach (DataRow row in dt.Rows)
                {
                    var u = new BudgetResultApiModel
                    {
                        KCategoryID = row[3].ToString().ToUpper(),
                        ShortName = row[14].ToString(),
                        ParentCategoryID = row[13].ToString().ToUpper(),
                        ParentShortName = row[15].ToString(),
                        Month = (int)row[0],
                        BudgetAmountTotal = (decimal)row[10],
                        BudgetAmountDescendants = (decimal)row[9],
                        BudgetAmount = (decimal)row[1],
                        ActualAmountTotal = (decimal)row[12],
                        ActualAmountDescendants = (decimal)row[11],
                        ActualAmount = (decimal)row[2],
                        Deviation = (decimal)row[12] - (decimal)row[10],
                        DeviationCum = (decimal)row[18],
                        BudgetTotCum = (decimal)row[16],
                        ActualTotCum = (decimal)row[17],
                        IsStockTracked = (row[18] != DBNull.Value) ? (bool)row[19] : false,
                    };
                    results.Add(u);

                }

                return new ApiResponse<BudgetResultListApiModel>
                {

                    Response = results
                };
                #endregion sql query


            }
            catch (Exception ex)
            {
                // Log error
                //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                // Throw it as normal
                throw;
            }

        }
        #endregion ReturnInvestmentValue

        #region ReturnInvestmentTransactions 

        [Route(ApiRoutes.ReturnInvestmentTransactions)]
        public async Task<ApiResponse> ReturnInvestmentTransactionsValueAsync([FromBody] ParameterBudgetApiModel model)

        {
            #region Get User

            // Get the current user
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                return new ApiResponse
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            #endregion

            #region sql query

            var para = new SqlParameter[2];

            para[0] = new SqlParameter("@kCategoryID", SqlDbType.UniqueIdentifier);
            para[1] = new SqlParameter("@Month", SqlDbType.Int);


            para[0].Value = !string.IsNullOrEmpty(model.BudgetID) ? new Guid(model.BudgetID) : (object)DBNull.Value;
            para[1].Value = model.BMonth;

            var SqlString = "EXEC [Finance].[spReturnBudgetDetail] @fBudgetID = '" + model.BudgetID + "' ,@month = '" + model.BMonth + "' ,@IsExpenditureReturn = '" + model.IsExpenditureReturn + "'";
            ;
            try
            {
                // Try and run the task



                var dataset = await GetDataSetAsync(SqlString);
                var dt = dataset.Tables[0];
                var results = new BudgetResultListApiModel();
                //var results = billingPeriodResultListApiModel;


                foreach (DataRow row in dt.Rows)
                {
                    var u = new BudgetResultApiModel
                    {
                        KCategoryID = row[3].ToString().ToUpper(),
                        ShortName = row[14].ToString(),
                        ParentCategoryID = row[13].ToString().ToUpper(),
                        ParentShortName = row[15].ToString(),
                        Month = (int)row[0],
                        BudgetAmountTotal = (decimal)row[10],
                        BudgetAmountDescendants = (decimal)row[9],
                        BudgetAmount = (decimal)row[1],
                        ActualAmountTotal = (decimal)row[12],
                        ActualAmountDescendants = (decimal)row[11],
                        ActualAmount = (decimal)row[2],
                        Deviation = (decimal)row[12] - (decimal)row[10],
                        DeviationCum = (decimal)row[18],
                        BudgetTotCum = (decimal)row[16],
                        ActualTotCum = (decimal)row[17],
                        IsStockTracked = (row[18] != DBNull.Value) ? (bool)row[19] : false,
                    };
                    results.Add(u);

                }

                return new ApiResponse<BudgetResultListApiModel>
                {

                    Response = results
                };
                #endregion sql query


            }
            catch (Exception ex)
            {
                // Log error
                //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                // Throw it as normal
                throw;
            }

        }
        #endregion ReturnInvestmentTransactions 

        #endregion Investments



        #endregion Financials

        #region Services
        #region LoadReadings
        /// <summary>
        /// Retrieves meter readings from Client API and updates database
        /// </summary>
        /// <param name="model">The search credentials</param>
        /// <returns>
        ///     Returns a list of hiearchy items if successful, 
        ///     otherwise returns the error reasons for the failure
        /// </returns>

        [Route(ApiRoutes.LoadReadings)]
            public async Task<ApiResponse> ReturnMeterReadingsAsync([FromBody] string model)
            {

                #region Get User

                // Get the current user
                var user = await mUserManager.GetUserAsync(HttpContext.User);

                // If we have no user...
                if (user == null)
                    return new ApiResponse
                    {
                        // TODO: Localization
                        ErrorMessage = "User not found"
                    };

                #endregion
                //First build webrequest to query API client and retrieve <List> of <Reading.
                #region sql query


                var para = new SqlParameter[3];
                para[0] = new SqlParameter("@ID", SqlDbType.VarChar);
                para[1] = new SqlParameter("@Date", SqlDbType.DateTime);
                para[2] = new SqlParameter("@Reading", SqlDbType.Decimal);

                var SqlString = "EXEC  [Services].[spDateForMeterCursor] @fClientID = NULL, @DateStart = NULL, @DateEnd = NULL";

                try
                {
                    // Try and run the task
                    var dataset = await GetDataSetAsync(SqlString);
                    var dt = dataset.Tables[0];
                    var hierarchyResultListApiModel = new HierarchyResultListApiModel();
                    var results = hierarchyResultListApiModel;


                    foreach (DataRow row1 in dt.Rows)
                    {
                        try
                        {
                            var param = (string)(row1[0]);
                            param = "https://api.netqedge.com/v1" + param;
                        //For testing a specific subset of data via api   2022-11-27 20:54:47.000
                        param = "https://api.netqedge.com/v1?From=2023-07-01%2000%3A00%3A00&To=2023-07-02%2012%3A30%3A00";
                        var serverResponse = default(HttpWebResponse);
                            serverResponse = await Get2Async(param);

                            var result1 = serverResponse.CreateWebRequestResult<WaterReading>();
                            if (result1.RawServerResponse != null)
                            {       // Deserialize raw response
                                    //var myObject = JsonConvert.DeserializeObject<WaterReading>(result1.RawServerResponse);


                                var ObjOrderList = Newtonsoft.Json.JsonConvert.DeserializeObject<List<WaterReading>>(result1.RawServerResponse);


                                foreach (var site in ObjOrderList)
                                {
                                    foreach (var row in site.Readings)
                                    {
                                        para[0].Value = row.DeviceId;
                                        para[1].Value = Convert.ToDateTime(row.timestamp);
                                        para[2].Value = Convert.ToDecimal(row.Value);
                                        //var dateTime = Convert.ToDateTime(row.timestamp.Substring(0, 18).Replace("T", " "));
                                        //para[1].Value = dateTime;
                                        try
                                        {
                                            // Try and run the task

                                            SqlString = "UPDATE [Services].[MeterReading] SET MeterReading = @Reading FROM [Services].[MeterReading] mr (NOLOCK)LEFT OUTER JOIN [Services].[Meter] m (NOLOCK)ON mr.fMeterID = m.[kMeterId]" +
                                             " WHERE  m.[Reference]= @Id  AND mr.Date = @Date  AND NOT MeterReading = @Reading";

                                            //TO DO: When running the query below from the server, the system updates a reading for a different meter but the same timestamp...
                                            //When running that same query directly on the database, the update (error) does not occur??? why
                                            //DECLARE @Date datetime = '2022-10-27 02:45:04',@Id nvarchar = 'C53AE8',@Reading decimal (10,3) =320.576
                                            //                                    UPDATE[Services].[MeterReading]
                                            //SET MeterReading = @Reading FROM[Services].[MeterReading] mr(NOLOCK)LEFT OUTER JOIN[Services].[Meter] m(NOLOCK)ON mr.fMeterID = m.[kMeterId] AND m.[Reference]= @Id WHERE mr.Date = @Date AND NOT MeterReading = @Reading
                                            _ = await ExecuteAsync(SqlString, para);
                                            SqlString = "INSERT INTO [Services].[MeterReading]([Date],[MeterReading],[fMeterID]) SELECT @Date,@Reading,m.[kMeterId]FROM [Services].[Meter] m (NOLOCK)LEFT OUTER JOIN [Services].[MeterReading]" +
                                                               " mr (NOLOCK)ON mr.Date = @Date  AND mr.MeterReading = @Reading AND mr.fMeterID = m.[kMeterId]WHERE m.[Reference]= @Id AND mr.MeterReading IS NULL";
                                            _ = await ExecuteAsync(SqlString, para);
                                        }
                                        catch (Exception ex)
                                        {
                                            // Log error
                                            //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                                            // Throw it as normal
                                            throw;
                                        }
                                    }
                                }

                            }
                            else
                            {
                                return new ApiResponse();
                            }
                        }
                        catch (Exception ex)
                        {
                            // Log error
                            //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                            // Throw it as normal
                            throw;
                        }

                    }


                }

                        catch (Exception ex)
                        {
                            // Log error
                            //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                            // Throw it as normal
                            throw;
                        }

                    return new ApiResponse();
            }
            #endregion
            #endregion LoadReadings
            #region BulkRecon
            #region ReturnBulkRecon
            /// <summary>
            /// Retrieves aggregate  water consumption of Bulk and serviced consumer meters
            /// </summary>
            /// <param name="model">The search credentials</param>
            /// <returns>
            ///     Returns the water consumption per selected Bulk Metr and period if successful, 
            ///     otherwise returns the error reasons for the failure
            /// </returns>

            [Route(ApiRoutes.ReturnBulkRecon)]
            public async Task<ApiResponse> ReturnBulkReadingAsync([FromBody] ParameterBulkReconApiModel model)

            {
                #region Get User

                // Get the current user
                var user = await mUserManager.GetUserAsync(HttpContext.User);

                // If we have no user...
                if (user == null)
                    return new ApiResponse
                    {
                        // TODO: Localization
                        ErrorMessage = "User not found"
                    };

                #endregion Get User

                #region sql query



                var SqlString = "EXEC  [Services].[spBulkMeterRecon]		@fPropertyID =  '" +model.BulkMeter+"' ,  @DateStart =' " + model.TimeStart.ToString() + "',  @DateEnd = '" + model.TimeEnd.ToString() + "'";
    ;
                try
                {
                    // Try and run the task
                    var dataset = await GetDataSetAsync(SqlString);
                    var dt = dataset.Tables[0];
                    var bulkReconResultListApiModel = new BulkReconResultListApiModel();
                    var results = bulkReconResultListApiModel;


                    foreach (DataRow row in dt.Rows)
                    {
                        var u = new BulkReconResultApiModel
                        {
                        BulkMeter =row[0].ToString(),
                        ShortName  = (string)row[1],
                        TimeSlotStart =(DateTime)row[2],
                        Missing=(int)row[3],
                        ChildMeters=(int)row[4],
                        VolumeIn = (float)row[5],
                        VolumeOut = (float)row[6],
                        VolumeDelta = (float)row[7],
                        MovingAvgDelta = (float)row[8],
                        PercDelta = (float)row[9],
                        MonthTotMvgAvg = (float)row[10],
                        MonthSlotMvgAvg = (float)row[11],
                        };
                        results.Add(u);

                    }

                    return new ApiResponse<BulkReconResultListApiModel>
                    {

                        Response = results
                    };
                    #endregion SQL Query


                }
                catch (Exception ex)
                {
                    // Log error
                    //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                    // Throw it as normal
                    throw;
                }




            }
            #endregion ReturnBulkRecon

            #region ReturnReconDetail   
            /// <summary>
            /// Retrieves individual readings for consumer meters (aggregated)
            /// </summary>
            /// <param name="model">Parameter API for retrieval of info</param>
            /// <returns>
            ///     Returns the water consumption per selected Bulk Metr and period if successful, 
            ///     otherwise returns the error reasons for the failure
            /// </returns>

            [Route(ApiRoutes.ReturnReconDetail)]
            public async Task<ApiResponse> ReturnReconDetailAsync([FromBody] ParameterBulkReconApiModel model)

            {
                #region Get User

                // Get the current user
                var user = await mUserManager.GetUserAsync(HttpContext.User);

                // If we have no user...
                if (user == null)
                    return new ApiResponse
                    {
                        // TODO: Localization
                        ErrorMessage = "User not found"
                    };

                #endregion

                #region sql query



                var SqlString = "EXEC [Services].[spCalculateVarianceChildReadingsMaster]	 @BulkPropertyID =  '" + model.BulkMeter + "' ,  @DateStart =' " + model.TimeStart.ToString() + "',  @DateEnd = '" + model.TimeEnd.ToString() + "',  @TODStart = '" + model.TODStart.ToString() + "',  @TODEnd = '" + model.TODEnd.ToString() + "',  @fDateReference = '" + model.DateReference.ToString() + "'";
                ;
                try
                {
                    // Try and run the task
                    var dataset = await GetDataSetAsync(SqlString);
                    var dt = dataset.Tables[0];
                    var bulkReconDetailResultListApiModel = new BulkReconDetailResultListApiModel();
                    var results = bulkReconDetailResultListApiModel;


                    foreach (DataRow row in dt.Rows)
                    {
                        var u = new BulkReconDetailResultApiModel
                        {
                            BulkMeter = row[1].ToString(),
                            ShortName = row[2].ToString(),
                            TimeStart = (DateTime)row[3],
                            Volume = (decimal)row[5],
                            MeterReadingCalc = (float)row[14],
                            ReadingTimePrior = (DateTime)row[6],
                            ReadingPrior = (float)row[7],
                            ReadingTimeNext = (DateTime)row[8],
                            ReadingNext = (float)row[9],
                            TimeEnd = (DateTime)row[4],
                            MeterReadingCalcE = (float)row[15],
                            ReadingTimePriorE = (DateTime)row[10],
                            ReadingPriorE = (float)row[11],
                            ReadingTimeNextE = (DateTime)row[12],
                            ReadingNextE = (float)row[13],


                        };
                        results.Add(u);

                    }

                    return new ApiResponse<BulkReconDetailResultListApiModel>
                    {

                        Response = results
                    };
                    #endregion sql query


                }
                catch (Exception ex)
                {
                    // Log error
                    //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                    // Throw it as normal
                    throw;
                }




            }
            #endregion BulkReconDetail
            #region MeterReading
            /// <summary>
            /// Retrieves individual readings for consumer meters (detail readings for period selectd)
            /// </summary>
            /// <param name="model">Parameter API for retrieval of info</param>
            /// <returns>
            ///     Returns the water consumption per selected Consumer meter and period if successful, 
            ///     otherwise returns the error reasons for the failure
            /// </returns>

            [Route(ApiRoutes.ReturnMeterReading)]
            public async Task<ApiResponse> ReturnMeterReadingAsync([FromBody] ParameterMeterReadingApiModel model)

            {
                #region Get User

                // Get the current user
                var user = await mUserManager.GetUserAsync(HttpContext.User);

                // If we have no user...
                if (user == null)
                    return new ApiResponse
                    {
                        // TODO: Localization
                        ErrorMessage = "User not found"
                    };

                #endregion

                #region sql query



                var SqlString = "EXEC [Services].[spGetMeterReadings]  @PropertyID = '" + model.PropertyID + "',@TimeStart = '" + model.TimeStart + "',@TimeEnd = '" + model.TimeEnd + "',@MeterType = '" + model.MeterType + "',@fDateReference = '" + model.DateReference + "'";
                ;
                try
                {
                    // Try and run the task
                    var dataset = await GetDataSetAsync(SqlString);
                    var dt = dataset.Tables[0];
                    var meterConsumptionResultListApiModel = new MeterConsumptionResultListApiModel();
                    var results = meterConsumptionResultListApiModel;


                    foreach (DataRow row in dt.Rows)
                    {
                        var u = new MeterConsumptionResultApiModel
                        {
                            Erf = row[1].ToString(),
                            Customer = row[2].ToString(),
                            Timestart = (DateTime)row[3],
                            Volume = (decimal)row[5],
                            MeterReading = (decimal)row[4],

                        };
                        results.Add(u);

                    }

                    return new ApiResponse<MeterConsumptionResultListApiModel>
                    {

                        Response = results
                    };
                    #endregion sql query


                }
                catch (Exception ex)
                {
                    // Log error
                    //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                    // Throw it as normal
                    throw;
                }
             }

                #endregion MeterReading
                #endregion BulkRecon
            #region Billing
                #region BillingDetail
                [Route(ApiRoutes.ReturnSWBilling)]
                public async Task<ApiResponse> ReturnSWBillingAsync([FromBody] ParameterBillingApiModel model)

                {
                    #region Get User

                    // Get the current user
                    var user = await mUserManager.GetUserAsync(HttpContext.User);

                    // If we have no user...
                    if (user == null)
                        return new ApiResponse
                        {
                            // TODO: Localization
                            ErrorMessage = "User not found"
                        };

            #endregion

                 #region sql query



                var SqlString = "EXEC [Services].[spGetSWConsumerBillingSand] 	 @fBillingPeriodID =  '" + model.BillingPeriodID + "'";
                //+"', @fDateReference = '" + model.DateEffective
                        ;
                        try
                        {
                            // Try and run the task
                            var dataset = await GetDataSetAsync(SqlString);
                            var dt = dataset.Tables[0];
                            var results = new HierarchyBillingResultListApiModel();
                            //var results = billingPeriodResultListApiModel;


                            foreach (DataRow row in dt.Rows)
                            {
                                var u = new HierarchyBillingResultApiModel
                                {
                                    ShortName = row[0].ToString(),
                                    Description = row[1].ToString(),
                                    KCategoryID = row[2].ToString(),
                                    ParentCategoryID = row[3].ToString(),
                                    DateEffective = (DateTime)row[4],
                                    DateDiscontinued = (DateTime)row[5],
                                    TotalConsumption = (decimal)row[6],
                                    WaterCost = (decimal)row[7],
                                    SewerCost = (decimal)row[8],
                                    TotalCost = (decimal)row[9],
                                    TimeStart = (DateTime)row[10],
                                    Startreading = (decimal)row[11],
                                    TimeEnd = (DateTime)row[12],
                                    Endreading = (decimal)row[13],
                                    DatePeriodStart = (DateTime)row.GetValue<DateTime>(14, Convert.ToDateTime("0001/01/01 00:00:00")),
                                    DatePeriodEnd = (DateTime)row.GetValue<DateTime>(15, Convert.ToDateTime("0001/01/01 00:00:00")),
                                    Volume = (decimal)row[16],
                                    VolumePredicted = (decimal)row[17],
                                    ThresholdW = (decimal)row[18],
                                    Basew = (decimal)row[19],
                                    Tariffw = (decimal)row[20],
                                    CostWater = (decimal)row[21],
                                    ThresholdS = (decimal)row[22],
                                    Bases = (decimal)row[23],
                                    Tariffs = (decimal)row[24],
                                    CostSewer = (decimal)row[25],
                                    DatePeriodStartN = (DateTime)row.GetValue<DateTime>(27, Convert.ToDateTime("0001/01/01 00:00:00")),
                                    DatePeriodEndN = (DateTime)row.GetValue<DateTime>(28, Convert.ToDateTime("0001/01/01 00:00:00")),
                                    VolumeN = (decimal)row[28],
                                    VolumePredictedN = (decimal)row[29],
                                    ThresholdWN = (decimal)row[31],
                                    BasewN = (decimal)row[32],
                                    TariffwN = (decimal)row[33],
                                    CostWaterN = (decimal)row[34],
                                    ThresholdSN = (decimal)row[36],
                                    BasesN = (decimal)row[37],
                                    TariffsN = (decimal)row[38],
                                    CostSewerN = (decimal)row[39],
                                    Adjustment = (decimal)row[40],
                                    AdjustmentN = (decimal)row[41],
                                    CostWaterAdjust = (decimal)row[42],
                                    CostSewerAdjust = (decimal)row[43],
                                    CostTotalAdjust = (decimal)row[44],
                                    Sequence = (int)row[45],

                                };
                                results.Add(u);




                            }

                            ////Print full result set to csv file
                            /////
                            //var outputFile = @"C:\Temp\billing.csv";
                            //using var writer = new StreamWriter(outputFile);
                            //using var csvOut = new CsvWriter(writer, CultureInfo.InvariantCulture);

                            //csvOut.WriteRecords(results);


                ///              return new ApiResponse<HierarchyBillingResultListApiModel>

                return new ApiResponse<HierarchyBillingResultListApiModel>
                            {

                                Response = results
                            };
                          #endregion sql query


                        }
                        catch (Exception ex)
                        {
                            // Log error
                            //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                            // Throw it as normal
                            throw;
                        }

                    }
        #endregion BillingDetail
        #region BillingDetailBreakdown

        [Route(ApiRoutes.ReturnSWBillingDetail)]
        public async Task<ApiResponse> ReturnSWBillingDetailAsync([FromBody] ParameterBillingApiModel model)

        {
            #region Get User

            // Get the current user
            var user = await mUserManager.GetUserAsync(HttpContext.User);

            // If we have no user...
            if (user == null)
                return new ApiResponse
                {
                    // TODO: Localization
                    ErrorMessage = "User not found"
                };

            #endregion

            #region sql query



            var SqlString = "EXEC [Services].[spGetSWConsumerBillingDetail] 	 @fBillingPeriodID =  '" + model.BillingPeriodID + "',@fPropertyID = '" + model.PropertyID + "'";
            //+"', @fDateReference = '" + model.DateEffective
            ;
            try
            {
                // Try and run the task
                var dataset = await GetDataSetAsync(SqlString);
                var dt = dataset.Tables[0];
                var results = new SWBillingDetailResultListApiModel();
                //var results = billingPeriodResultListApiModel;


                foreach (DataRow row in dt.Rows)
                {
                    var u = new SWBillingDetailResultApiModel
                    {
                        ShortName = row[1].ToString(),
                        Description = row[36].ToString(),
                        KCategoryID = row[3].ToString(),
                        //ParentCategoryID = row[3].ToString(),

                        DateEffective = (DateTime)row.GetValue<DateTime>(8, Convert.ToDateTime("0001/01/01 00:00:00")),
                        WaterCost = (decimal)row.GetValue<decimal>(5),
                        //WaterCost = (decimal)row[5],
                        SewerCost = (decimal)row.GetValue<decimal>(4),
                        CostWaterAdjust = (decimal)row.GetValue<decimal>(7, 0.00M),
                        CostSewerAdjust = (decimal)row.GetValue<decimal>(6, 0.00M),
                        TimeStart = (DateTime)row.GetValue<DateTime>(9, Convert.ToDateTime("0001/01/01 00:00:00")),

                        TimeEnd = (DateTime)row.GetValue<DateTime>(10, Convert.ToDateTime("0001/01/01 00:00:00")),
                        Endreading = (decimal)row.GetValue<decimal>(18, 0.00M),
                        Startreading = (decimal)row.GetValue<decimal>(14, 0.00M),
                        DatePeriodStart = (DateTime)row.GetValue<DateTime>(13, Convert.ToDateTime("0001/01/01 00:00:00")),
                        DatePeriodEnd = (DateTime)row.GetValue<DateTime>(12, Convert.ToDateTime("0001/01/01 00:00:00")),
                        Volume = (decimal)row.GetValue<decimal>(30, 0.00M),

                        //////////////////VolumePredicted = (decimal)row[17],
                        //////////////////ThresholdW = (decimal)row[18],
                        //////////////////Basew = (decimal)row[19],
                        //////////////////Tariffw = (decimal)row[20],
                        //////////////////CostWater = (decimal)row[21],
                        //////////////////ThresholdS = (decimal)row[22],
                        //////////////////Bases = (decimal)row[23],
                        //////////////////Tariffs = (decimal)row[24],
                        //////////////////CostSewer = (decimal)row[25],
                        ///
                        MeterReadingSP = (decimal)row.GetValue<decimal>(24, 0.00M),
                        DateSP = (DateTime)row.GetValue<DateTime>(25, Convert.ToDateTime("0001/01/01 00:00:00")),
                        MeterReadingSN = (decimal)row.GetValue<decimal>(26, 0.00M),
                        DateSN = (DateTime)row.GetValue<DateTime>(27, Convert.ToDateTime("0001/01/01 00:00:00")),
                        MeterReadingFP = (decimal)row.GetValue<decimal>(20, 0.00M),
                        DateFP = (DateTime)row.GetValue<DateTime>(21, Convert.ToDateTime("0001/01/01 00:00:00")),
                        MeterReadingFN = (decimal)row.GetValue<decimal>(22,0.00M),
                        DateFN = (DateTime)row.GetValue<DateTime>(23, Convert.ToDateTime("0001/01/01 00:00:00")),
                        BillingStart = (DateTime)row.GetValue<DateTime>(28, Convert.ToDateTime("0001/01/01 00:00:00")),
                        BillingEnd = (DateTime)row.GetValue<DateTime>(29, Convert.ToDateTime("0001/01/01 00:00:00")),
                        ReadingStart= (decimal)row.GetValue<decimal>(37, 0.00M),
                        ReadingEnd = (decimal)row.GetValue<decimal>(38, 0.00M),
                        //////////////DatePeriodEndN = (DateTime)row[27],
                        //////////////VolumeN = (decimal)row[28],
                        //////////////VolumePredictedN = (decimal)row[29],
                        ////////////////ThresholdWN = (decimal)row[30],
                        ////////////////BasewN = (decimal)row[31],
                        ////////////////TariffwN = (decimal)row[32],
                        ////////////////CostWaterN = (decimal)row[33],
                        ////////////////ThresholdSN = (decimal)row[36],
                        ////////////////BasesN = (decimal)row[37],
                        ////////////////TariffsN = (decimal)row[38],
                        ////////////////CostSewerN = (decimal)row[39],
                        ////////////////Adjustment = (decimal)row[40],
                        ////////////////AdjustmentN = (decimal)row[41],
                        //////////////CostWaterAdjust = (decimal)row[7],
                        //////////////CostSewerAdjust = (decimal)row[8],


                    };
                    results.Add(u);



                }

                return new ApiResponse<SWBillingDetailResultListApiModel>
                {

                    Response = results
                };
                #endregion sql query


            }
            catch (Exception ex)
            {
                // Log error
                //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                // Throw it as normal
                throw;
            }

        }

        #endregion BillingDetailBreakdown

        #region BillingPeriodAdjustment
        /// <summary>
        /// Retrieves aggregate  water consumption of Bulk and serviced consumer meters
        /// </summary>
        /// <param name="model">The search credentials</param>
        /// <returns>
        ///     Returns the water consumption per selected Bulk Metr and period if successful, 
        ///     otherwise returns the error reasons for the failure
        /// </returns>

        [Route(ApiRoutes.BillingPeriodAdjustment)]
                    public async Task<ApiResponse> BillingPeriodAdjustmentAsync([FromBody] ParameterBillingAdjustmentApiModel model)

                    {
                        #region Get User

                        // Get the current user
                        var user = await mUserManager.GetUserAsync(HttpContext.User);

                        // If we have no user...
                        if (user == null)
                            return new ApiResponse
                            {
                                // TODO: Localization
                                ErrorMessage = "User not found"
                            };

                        #endregion Get User

                        #region sql query



                        var SqlString = "EXEC [Services].[spAddBillingAdjustment]	 @fPropertyID =  '" + model.FPropertyID + "' ,  @fBillingPeriodID = '" + model.FBillingPeriodID + "' " +
                            ",@TimePeriodStart =' " + model.DateStart.ToString() + "',  @Adjustment = '" + model.Adjustment.ToString() + "',  @DateEffective = '" + model.DateEffective.ToString() + "',  @fChangeID = '" + model.FChangeID + "'";



                        try

                        {
                            // Try and run the task
                            _ = await ExecuteAsync(SqlString);
                            #endregion sql query      
                        }

                        catch (Exception ex)
                        {
                            // Log error
                            //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                            // Throw it as normal
                            throw;
                        }
                        var results = new HierarchyResultListApiModel();
                        return new ApiResponse<HierarchyResultListApiModel>
                        {
                            Response = results
                        };
                    }


                 #endregion BillingPeriodAdjustment
            #endregion Billing
        #endregion Services

        #region Hierarchy

        /// <summary>
        /// Returns Hierarchy for Navigation
        /// </summary>
        /// <param name="model">The search credentials</param>
        /// <returns>
        ///     Returns a list of hiearchy items if successful, 
        ///     otherwise returns the error reasons for the failure
        /// </returns>


        [Route(ApiRoutes.ReturnHierarchy)]

            public async Task<ApiResponse<HierarchyResultListApiModel>> ReturnHierarchyAsync([FromBody]string model)
            {
                #region Get User

                // Get the current user
                var user = await mUserManager.GetUserAsync(HttpContext.User);

                // If we have no user...
                if (user == null)
                    return new ApiResponse<HierarchyResultListApiModel>
                    {
                        // TODO: Localization
                        ErrorMessage = "User not found"
                    };

            #endregion //Get User

            #region sql query
            var SqlString = "SELECT  c.[ShortName],coalesce(c.[Description],'') Description,coalesce(convert(nvarchar(50),c.[KCategoryID]),'') KCategoryID, coalesce(convert(nvarchar(50),c.[ParentCategoryID]),'') ParentCategoryID," +
                "coalesce(convert(nvarchar(50),c.[fIconID]),'') Icon,coalesce(c.DateEffective,convert(datetime,'1753/1/1'))DateEffective,coalesce(c.DateDiscontinued,convert(datetime,'9999/12/31'))DateDiscontinued,coalesce(convert(nvarchar(50),c.[fChangeID]),'') fChangeID,c.[isUnderReview],c.[isNewElement]," +
                "coalesce(c.[Page],'') Page, coalesce(c.[Root],'') Root,c.[isMenuItem],coalesce(convert(nvarchar(50),t.[KCategoryID]),'') FHierarchyTypeID,coalesce(t.ShortName,'') HierarchyType, coalesce(convert(nvarchar(50),c.[FClientID]),'') FClientID FROM [Admin].[HierarchyGeneric] c LEFT OUTER JOIN  [Admin].[HierarchyGeneric] p on p.kCategoryID = c.ParentCategoryID AND p.fHierarchyID = c.fHierarchyID  " +
                "LEFT OUTER JOIN[Admin].[HierarchyGeneric] t on t.kCategoryID = c.fHierarchyTypeID WHERE c.fHierarchyID = " +
                "'" + model + "'";
            ;// " + model;

            try
            {
                    // Try and run the task
                    var dataset = await GetDataSetAsync(SqlString);
                    var dt = dataset.Tables[0];
                    var hierarchyResultListApiModel = new HierarchyResultListApiModel();
                    var results = hierarchyResultListApiModel;


                    foreach (DataRow row in dt.Rows)
                    {
                        var u = new HierarchyResultApiModel
                        {
                            ShortName = (string)(row[0]),
                            Description = (string)row[1],
                            KCategoryID = (string)row[2],
                            ParentCategoryID = (string)row[3],
                            FHierarchyID = model,
                            FIconID = (string)row[4],
                            DateEffective =  (DateTime)row[5],
                            DateDiscontinued =  (DateTime)row[6],
                            KChangeID = (string)row[7],
                            IsUnderReview =  (row[8] != DBNull.Value) ?   (bool)row[8] :false ,
                            IsNewElement = false,
                            Page = (string)row[10],
                            Root = (string)row[11],
                            IsMenuItem = (row[12] != DBNull.Value) ? (bool)row[12] : false,
                            HierarchyTypeID = (string)row[13],
                            HierarchyType = (string)row[14],
                            FClientID = (string)row[15],
                        };
                        var mShortName = u.ShortName;
                        results.Add(u);

                    }
                    var matches = results.Where(x => x.ShortName == "Brendon Snakes").ToList();
                    return new ApiResponse<HierarchyResultListApiModel>
                    {

                        Response = results
                    };
                    #endregion //sql query


                }
                catch (Exception ex)
                {
                    // Log error
                    //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                    // Throw it as normal
                    throw;
                }
                //var SqlString1 =  "SELECT  [ShortName],coalesce([Description],'') Description,coalesce([Card],'')Card,coalesce([Frequency],'')Frequency,coalesce(convert(nvarchar(50),[KCategoryID]),'') KCategoryID,coalesce(convert(nvarchar(50),[ParentCategoryID]),'') ParentCategoryID,coalesce(convert(nvarchar(50),[fIconID]),'') Icon FROM [Kaizen]." + model;// [Finance].[vwFinHierarchy]";

                #region Find Users


                //convert response into HierarchyListDataModel
                #endregion //Find Users
            }

            /// <summary>
            /// Returns Hierarchy for Navigation
            /// </summary>
            /// <param name="model">The search credentials</param>
            /// <returns>
            ///     Returns a list of hierarchy items if successful, 
            ///     otherwise returns the error reasons for the failure
            /// </returns>


            [Route(ApiRoutes.GenericHierarchyLookup)]

            public async Task<ApiResponse> GenericHierarchyLookupAsync([FromBody] ParameterHierarchyItemSelectApiModel model)
            {
                #region Get User

                // Get the current user
                var user = await mUserManager.GetUserAsync(HttpContext.User);

                // If we have no user...
                if (user == null)
                    return new ApiResponse<HierarchyResultListApiModel>
                    {
                        // TODO: Localization
                        ErrorMessage = "User not found"
                    };

            #endregion //Get User

            if (model.DateTarget == Convert.ToDateTime("0001/01/01 00:00:00"))
                model.DateTarget = Convert.ToDateTime("1753/01/01 12:01:00");

            var para = new SqlParameter[7];
            para[0] = new SqlParameter("@fHierarchyID", SqlDbType.UniqueIdentifier);
            para[1] = new SqlParameter("@fClientID", SqlDbType.UniqueIdentifier);
            para[2] = new SqlParameter("@fHierarchyTypeID", SqlDbType.UniqueIdentifier);
            para[3] = new SqlParameter("@fRootID", SqlDbType.UniqueIdentifier);
            para[4] = new SqlParameter("@Level", SqlDbType.Int);
            para[5] = new SqlParameter("@DateTarget", SqlDbType.DateTime);
            para[6] = new SqlParameter("@isUnderReview", SqlDbType.Bit);


            para[0].Value = !string.IsNullOrEmpty(model.FHierarchyID) ? new Guid(model.FHierarchyID) : (object)DBNull.Value;
            para[1].Value = !string.IsNullOrEmpty(model.ClientID) ? new Guid(model.ClientID) : (object)DBNull.Value;
            para[2].Value = !string.IsNullOrEmpty(model.HierarchyTypeID) ? new Guid(model.HierarchyTypeID) : (object)DBNull.Value;
            para[3].Value = !string.IsNullOrEmpty(model.RootID) ? new Guid(model.RootID) : (object)DBNull.Value;
            para[4].Value = model.Level;
            para[5].Value = model.DateTarget;
            para[6].Value = model.IsUnderReview;

            #region sql query





            var SqlString = "EXEC  [Admin].[GenericHierarchyLookup0]   @fHierarchyID,@fClientID,@fHierarchyTypeID,@fRootID,@Level, @DateTarget, @isUnderReview";

            //{ SqlString = "EXEC[Admin].[GenericHierarchyLookup]  	 @monthbeg,@monthend,@fClientID,@fCategoryID,@kBudgetID,@fPartyID,@fProjectID,@fPersonID,@fAssetID,@fAccountID,@isNotCategory,@isNotSupplier,@isNotAccount"; }

            //if (model.RootID != null)
            //        { SqlString = "EXEC  [Admin].[GenericHierarchyLookup]   @fHierarchyID = NULL,  @fClientID = NULL,  @Level = 100, @fHierarchyTypeID = NULL, @fRootID = '" + model.RootID + "',@DateTarget= '" + model.DateTarget + "',@UserID= '" + user.Id + "'"; }

            //        //{ SqlString = "EXEC  [Admin].[GenericHierarchyLookup]   @fHierarchyID = '" + model.FHierarchyID + "',  @fClientID = '" + model.ClientID + "',  @Level = 100, @fHierarchyTypeID = NULL, @fRootID = '" + model.RootID + "'"; }
            //    else
            //        if (model.FHierarchyID == null)
            //        { SqlString = "EXEC  [Admin].[GenericHierarchyLookup]   @fHierarchyID = NULL,  @fRootID = NULL,  @Level ='" + model.Level + "',  @fClientID = '" + model.ClientID + "', @fHierarchyTypeID = '" + model.HierarchyTypeID + "',@DateTarget= '" + model.DateTarget + "',@UserID= '" + user.Id + "'"; }
            //else
            //        { SqlString = "EXEC  [Admin].[GenericHierarchyLookup]   @fHierarchyID = '" + model.FHierarchyID + "',  @fClientID ='" + model.ClientID + "', @fRootID = NULL,  @Level = 100, @fHierarchyTypeID = NULL,@DateTarget= '" + model.DateTarget + "',@UserID= '" + user.Id + "'"; }
            try
                {
                    // Try and run the task
                    var dataset = await GetDataSetAsync(SqlString,para);
                    var dt = dataset.Tables[0];
                    var hierarchyResultListApiModel = new HierarchyResultListApiModel();
                    var results = hierarchyResultListApiModel;


                    foreach (DataRow row in dt.Rows)
                    {
                        var u = new HierarchyResultApiModel
                        {
                            ShortName = (string)(row[0]),
                            Description = (string)row[1],
                            KCategoryID = (string)row[2],
                            ParentCategoryID = (string)row[3],
                            FHierarchyID = (string)row[13],
                            FIconID = (string)row[4],
                            DateEffective = (DateTime)row[5],
                            DateDiscontinued = (DateTime)row[6],
                            KChangeID = (string)row[7],

                            IsUnderReview = (row[8] != DBNull.Value) ? (bool)row[8] : false,
                            IsNewElement = false,
                            Page = (string)row[10],
                            Root = (string)row[11],
                            IsMenuItem = (row[12] != DBNull.Value) ? (bool)row[12] : false,
                            Level = (int)row[14],
                            FClientID = (string)row[15],
                            HierarchyTypeID = (string)row[16],
                        };
                        var mShortName = u.ShortName;
                        results.Add(u);

                    }
                    var matches = results.Where(x => x.ShortName == "Brendon Snakes").ToList();
                    return new ApiResponse<HierarchyResultListApiModel>
                    {

                        Response = results
                    };
                    #endregion //sql query


                }
                catch (Exception ex)
                {
                    // Log error
                    //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                    // Throw it as normal
                    throw;
                }
                //var SqlString1 =  "SELECT  [ShortName],coalesce([Description],'') Description,coalesce([Card],'')Card,coalesce([Frequency],'')Frequency,coalesce(convert(nvarchar(50),[KCategoryID]),'') KCategoryID,coalesce(convert(nvarchar(50),[ParentCategoryID]),'') ParentCategoryID,coalesce(convert(nvarchar(50),[fIconID]),'') Icon FROM [Kaizen]." + model;// [Finance].[vwFinHierarchy]";

                #region Find Users


                //convert response into HierarchyListDataModel
                #endregion //Find Users
            }


            [Route(ApiRoutes.PersistHierarchy)]
            /// <summary>
            /// Persist hierarchy changes made on front end
            /// </summary>
            /// <param name="mPersist"></param>
            /// <returns></returns>
            public async Task<ApiResponse<HierarchyResultListApiModel>> PersistHierarchyAsync([FromBody]HierarchyResultListApiModel mPersist)

            {
                    #region Get User

                    // Get the current user
                    var user = await mUserManager.GetUserAsync(HttpContext.User);

                    // If we have no user...
                    if (user == null)
                        return new ApiResponse<HierarchyResultListApiModel>
                        {
                            // TODO: Localization
                            ErrorMessage = "User not found"
                        };

                #endregion //Get User   
                    //TO Do: solve the problem of identifying a group of elements by the root ID, when auto generating first element  of hierarchy menu elements - won't work unless root is also included...
                var results = mPersist.Where(x => x.ParentCategoryID == "00000000-0000-0000-0000-000000000000").OrderBy(x => x.ShortName).ToList();

                var mHierarchyLink = results.FirstOrDefault().KCategoryID;


                var para = new SqlParameter[17];
                para[0] = new SqlParameter("@ShortName", SqlDbType.NVarChar);
                para[1] = new SqlParameter("@Description", SqlDbType.NVarChar);
                para[2] = new SqlParameter("@kCategoryID", SqlDbType.UniqueIdentifier);
                para[3] = new SqlParameter("@ParentCategoryID", SqlDbType.UniqueIdentifier);
                para[4] = new SqlParameter("@fIconID", SqlDbType.UniqueIdentifier);
                para[5] = new SqlParameter("@DateEffective", SqlDbType.DateTime);
                para[6] = new SqlParameter("@DateDiscontinued", SqlDbType.DateTime);
                para[7] = new SqlParameter("@fChangeID", SqlDbType.UniqueIdentifier);
                para[8] = new SqlParameter("@isUnderReview", SqlDbType.Bit);
                para[9] = new SqlParameter("@isNewElement", SqlDbType.Bit);
                para[10] = new SqlParameter("@Page", SqlDbType.NVarChar);
                para[11] = new SqlParameter("@Root", SqlDbType.NVarChar);
                para[12] = new SqlParameter("@isMenuItem", SqlDbType.Bit);
                para[13] = new SqlParameter("@fHierarchyID", SqlDbType.UniqueIdentifier);
                para[14] = new SqlParameter("@HierarchyTypeID", SqlDbType.UniqueIdentifier);
                para[15] = new SqlParameter("@ClientID", SqlDbType.UniqueIdentifier);
                para[16] = new SqlParameter("@Action", SqlDbType.NVarChar);


            //var SqlString = "INSERT INTO [Admin].[HierarchyGeneric]  (ShortName,Description,kCategoryID,ParentCategoryID,fIconID,DateEffective,DateDiscontinued,fChangeID,isUnderReview,isNewElement)" +// ) " +
            //    "VALUES (@ShortName,@Description,@kCategoryID,@ParentCategoryID,@fIconID,@DateEffective,@DateDiscontinued,@fChangeID,@isUnderReview,@isNewElement)";//)";
            //var SqlString = "INSERT INTO [Admin].[HierarchyGeneric]  (fHierarchyID,ShortName,Description,kCategoryID,ParentCategoryID,DateEffective,DateDiscontinued,fChangeID,isUnderReview,isNewElement,Page,Root,isMenuItem,fHierarchyTypeID,fClientID,TimeStamp)" +// ) " +

            //    "VALUES (@fHierarchyID,@ShortName,@Description,@kCategoryID,@ParentCategoryID,@DateEffective,@DateDiscontinued,@fChangeID,@isUnderReview,@isNewElement,@Page,@Root,@isMenuItem,@HierarchyTypeID,@ClientID, SYSDATETIME())";//)";

            var SqlString = "EXEC [Admin].[spGenericHierarchyCRUD] @fHierarchyID,@ShortName,@Description,@kCategoryID,@ParentCategoryID,@DateEffective,@DateDiscontinued,@fChangeID,@isUnderReview,@isNewElement,@Page,@Root,@isMenuItem,@HierarchyTypeID,@ClientID,@Action";

            //If elements are to be added, insert into backend
            results = mPersist.Where(x => x.IsNewElement == true).OrderBy(x => x.ShortName).ToList();//
                if (results.Count >0)

            
                { foreach (var row in results)
                    {
                        para[0].Value =  row.ShortName;
                        para[1].Value = row.Description;
                        para[2].Value = new Guid(row.KCategoryID);
                        if (row.ParentCategoryID == null || row.ParentCategoryID == "")
                            para[3].Value = Guid.NewGuid();
                        else
                            para[3].Value = new Guid(row.ParentCategoryID);

                        if (row.FIconID == null||row.FIconID =="")
                        para[4].Value = Guid.NewGuid();
                        else
                        para[4].Value = new Guid(row.FIconID); 
                        if (row.DateEffective != Convert.ToDateTime("0001/01/01 00:00:00"))
                            para[5].Value = row.DateEffective;
                        else
                            para[5].Value = Convert.ToDateTime("1753/01/01 00:00:00");
                        if (row.DateDiscontinued != Convert.ToDateTime("0001/01/01 00:00:00"))
                            para[6].Value = row.DateDiscontinued;
                        else
                            para[6].Value = Convert.ToDateTime("9999/12/31 00:00:00");

                        if (row.KChangeID != null)
                        { para[7].Value = new Guid(row.KChangeID); }
                        else
                            para[7].Value = Guid.NewGuid();

                        para[8].Value = row.IsUnderReview;
                        para[9].Value = row.IsNewElement;
                        if (row.Page == null)
                        { para[10].Value = DBNull.Value; }
                        else
                        { para[10].Value = row.Page; }
                        if (row.Root == null)
                        { para[11].Value = DBNull.Value; }
                        else
                        { para[11].Value = row.Root; }

                        para[12].Value = row.IsMenuItem;
                        para[13].Value = new Guid(row.FHierarchyID);
                        if (row.HierarchyTypeID != null && row.HierarchyTypeID != "")
                        {
                            para[14].Value = new Guid(row.HierarchyTypeID);
                        }
                        else
                            //para[14].Value = Guid.NewGuid();
                            para[14].Value = DBNull.Value;
                        if (row.FClientID != null && row.FClientID != "")
                        {
                            para[15].Value = new Guid(row.FClientID);
                        }
                        else
                        //para[14].Value = Guid.NewGuid();
                        para[15].Value = DBNull.Value;
                        para[16].Value = "a";
                    try
                        {
                            // Try and run the task
                            _ = await ExecuteAsync(SqlString, para);

                        }
                        catch (Exception ex)
                        {
                            // Log error
                            //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                            // Throw it as normal
                            throw;
                        }
 
                    }
                 }

                SqlString = "UPDATE [Admin].[HierarchyGeneric] SET ShortName = @ShortName,Description = @Description,kCategoryID = @kCategoryID," +
                    "ParentCategoryID = @ParentCategoryID,fIconID = @fIconID,DateEffective = @DateEffective,DateDiscontinued = @DateDiscontinued,fChangeID = @fChangeID," +
                    "isUnderReview = @isUnderReview,isNewElement = @isNewElement,Page = @Page,Root = @Root,isMenuItem =@isMenuItem, fHierarchyTypeID = @HierarchyTypeID WHERE kCategoryID = @kCategoryID "; 

                //If elements are to be updated, insert into backend
                results = mPersist.Where(x => x.IsNewElement != true ||x.IsUnderReview == true).OrderBy(x => x.ShortName).ToList();//
                if (results.Count > 0)

                {
                    foreach (var row in results)
                    {

                        para[0].Value = row.ShortName;
                        para[1].Value = row.Description;
                        para[2].Value = new Guid(row.KCategoryID);
                        if (row.ParentCategoryID == null || row.ParentCategoryID == "")
                            para[3].Value = Guid.NewGuid();
                        else
                            para[3].Value = new Guid(row.ParentCategoryID);

                        if (row.FIconID == null || row.FIconID == "")
                            para[4].Value = Guid.NewGuid();
                        else
                            para[4].Value = new Guid(row.FIconID);
                        if (row.DateEffective != Convert.ToDateTime("0001/01/01 00:00:00"))
                            para[5].Value = row.DateEffective;
                        else
                            para[5].Value = Convert.ToDateTime("1753/01/01 00:00:00");
                        if (row.DateDiscontinued != Convert.ToDateTime("0001/01/01 00:00:00"))
                            para[6].Value = row.DateDiscontinued;
                        else
                            para[6].Value = Convert.ToDateTime("9999/12/31 00:00:00");

                        if (row.KChangeID != null && row.KChangeID != "" )
                        { para[7].Value = new Guid(row.KChangeID); }
                        else
                            para[7].Value = Guid.NewGuid();

                        para[8].Value = row.IsUnderReview;
                        para[9].Value = row.IsNewElement;
                        if (row.Page == null)
                        { para[10].Value = DBNull.Value; }
                        else
                        { para[10].Value = row.Page; }
                        if (row.Root == null)
                        { para[11].Value = DBNull.Value; }
                        else
                        { para[11].Value = row.Root; }
                        para[12].Value = row.IsMenuItem;
                        para[13].Value = new Guid(row.FHierarchyID);
                        if (row.HierarchyTypeID != null && row.HierarchyTypeID != "")
                        { para[14].Value = new Guid(row.HierarchyTypeID);
                        }
                        else
                            //para[14].Value = Guid.NewGuid();
                            para[14].Value = new Guid("00000000-0000-0000-0000-000000000000");
                        if (row.FClientID != null && row.FClientID != "")
                        {
                            para[15].Value = new Guid(row.FClientID);
                        }
                        else
                        //para[14].Value = Guid.NewGuid();
                        para[15].Value = DBNull.Value;
                        para[16].Value = "a";
                    try
                    
                        {
                            // Try and run the task
                            _ = await ExecuteAsync(SqlString, para);

                        }
                        catch (Exception ex)
                        {
                            // Log error
                            //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                            // Throw it as normal
                            throw;
                        }


                    }
                }

                SqlString = "Delete from [Admin].[HierarchyGeneric]  WHERE kCategoryID = @kCategoryID AND DateEffective = @DateEffective";

                //If elements are to be deleted, find and remove
                results = mPersist.Where(x => x.IsDeleteElement == true && x.IsUnderReview == true).OrderBy(x => x.ShortName).ToList();//
                if (results.Count > 0)

                {
                    foreach (var row in results)
                    {
 
                        para[2].Value = new Guid(row.KCategoryID);

                        if (row.DateEffective != Convert.ToDateTime("0001/01/01 00:00:00"))
                            para[5].Value = row.DateEffective;
                        else
                            para[5].Value = Convert.ToDateTime("1753/01/01 00:00:00");



                        try
                        {
                            // Try and run the task
                            _ = await ExecuteAsync(SqlString, para);

                        }
                        catch (Exception ex)
                        {
                            // Log error
                            //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                            // Throw it as normal
                            throw;
                        }
                    }
                }



                        #region sql query



                        //var dt = dataset.Tables[0];
                        //var hierarchyResultListApiModel = new HierarchyResultListApiModel();
                        //var results = hierarchyResultListApiModel;


                        //foreach (DataRow row in dt.Rows)
                        //{
                        //    var u = new HierarchyResultApiModel
                        //    {
                        //        ShortName = (string)(row[0]),
                        //        Description = (string)row[1],
                        //        Card = (string)row[2],
                        //        Frequency = (int)row[3],
                        //        KCategoryID = (string)row[4],
                        //        ParentCategoryID = (string)row[5],
                        //        FIconID = (string)row[6]
                        //    };

                        //    results.Add(u);

                        //}
                        return new ApiResponse<HierarchyResultListApiModel>
                {
                        //Response = results
                    };
                #endregion //sql query

                #region Find Users


                #endregion //Find Users
            }
      
            #endregion

        #region Private Helpers

        /// <summary>
        /// Sends the given user a new verify email link
        /// </summary>
        /// <param name="user">The user to send the link to</param>
        /// <returns></returns>
        private async Task SendUserEmailVerificationAsync(ApplicationUser user)
        {
            // Get the user details
            var userIdentity = await mUserManager.FindByNameAsync(user.UserName);

            // Generate an email verification code
            var emailVerificationCode = await mUserManager.GenerateEmailConfirmationTokenAsync(user);

            // TODO: Replace with APIRoutes that will contain the static routes to use
            var confirmationUrl = $"http://{Request.Host.Value}/api/verify/email/?userId={HttpUtility.UrlEncode(userIdentity.Id)}&emailToken={HttpUtility.UrlEncode(emailVerificationCode)}";

            // Email the user the verification code
            await FasettoEmailSender.SendUserVerificationEmailAsync(user.UserName, userIdentity.Email, confirmationUrl);
        }


        //EXECUTE ASYNC
        public Task<int> ExecuteAsync(string sSQL, params SqlParameter[] parameters) => Task.Run(() =>
                {
                    using (var newConnection = new SqlConnection(Configuration["ConnectionStrings:DefaultConnection"]))
                    using (var newCommand = new SqlCommand(sSQL, newConnection))
                    {
                        newCommand.CommandType = CommandType.Text;
                        if (parameters != null) newCommand.Parameters.AddRange(parameters);

                        newConnection.Open();
                        var feedback = newCommand.ExecuteNonQuery();
                        newCommand.Parameters.Clear();
                        return feedback;
                    }
                });

        // RETURN DATASET
        public Task<DataSet> GetDataSetAsync(string sSQL, params SqlParameter[] parameters)

            {
                return Task.Run(() =>


                {
                    try
                    { 
                    
                        using (var newConnection = new SqlConnection(Configuration["ConnectionStrings:DefaultConnection"]))
                        using (var mySQLAdapter = new SqlDataAdapter(sSQL, newConnection))
                        {
                            mySQLAdapter.SelectCommand.CommandType = CommandType.Text;
                            if (parameters != null) mySQLAdapter.SelectCommand.Parameters.AddRange(parameters);

                            var myDataSet = new DataSet();
                            _ = mySQLAdapter.Fill(myDataSet);
                            return myDataSet;
                        }
                    }
                    catch (Exception ex)
                    {
                        // Log error
                        //Logger.LogErrorSource(ex.ToString(), origin: origin, filePath: filePath, lineNumber: lineNumber);

                        // Throw it as normal
                        throw;
                    }
                });
            }
        //}


            
    
            
        /// <summary>
        /// Connedts with the API to retkurn a list Object of the required type
        /// </summary>
        /// <returns></returns>
        public  static async Task<HttpWebResponse> Get2Async(string uri)
        {
            var request1 = WebRequest.CreateHttp(uri);//?From=2022-10-19T18%3A13%3A31.001&To=2022-10-20T20%3A13%3A31.000; /// v1//RouteHelpers.GetAbsoluteRoute(ApiRoutes.LoadReadings));
            request1.Method = HttpMethod.Get.ToString();
            request1.Headers.Add("x-api-key: UbCZyYRin01xwXdFwda4Z901Qax0OywBzzHTDSA5");

            //cDN1TVJOcENZWUdYV1JMdnptaXZTemNVU3Y2UG1HZU46RjZDQzFCQ0RFMjAwNTY5Mzg0RkQxQzUyNUZCQUU2RURFM0JGNEQ0M0RGMEIxMTJDMEUxQTJEODA3NTM1RTI4Qg ==

            //" ? From = 2022 - 10 - 19T18 % 3A13 % 3A31.001 & To = 2022 - 10 - 19T20 % 3A13 % 3A31.000l"); ;
            //var result = await request1.GetResponseAsync();
            try
            {
                // Return the raw server response
                return await request1.GetResponseAsync() as HttpWebResponse;
            }
            // Catch Web Exceptions (which throw for things like 401)
            catch (WebException ex)
            {
                // If we got a response...
                if (ex.Response is HttpWebResponse httpResponse)
                    // Return the response
                    return httpResponse;

                // Otherwise, we don't have any information to be able to return
                // So re-throw
                throw;
            }


        }
        //}
        //}


    }

    #endregion

        #region ExtensionMethod
    public static class ExtensionMethods
    {
        public static T? GetValue<T>(this DataRow row, int columnIndex) where T : struct
        {
            var Test = row[5];
            _ = row[columnIndex];
            if (row[columnIndex] is T t)
                //if (row[5] is T t)

                return t;
            return null;
        }

        public static T GetValue<T>(this DataRow row, int columnIndex, T defaultValue)
        {
            return (row[columnIndex] is T t) ? t : defaultValue;
        }
    }
    #endregion
}
