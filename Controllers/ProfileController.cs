using LinkUp.Models.Domain;
using LinkUp.Models.ViewModels;
using LinkUp.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace LinkUp.Controllers
{
    [Authorize]
    public class ProfileController : Controller
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly IFriendService _friendService;
        private readonly IFileService _fileService;
        private readonly IPostService _postService;

        public ProfileController(
            UserManager<AppUser> userManager,
            IFriendService friendService,
            IFileService fileService,
            IPostService postService)
        {
            _userManager = userManager;
            _friendService = friendService;
            _fileService = fileService;
            _postService = postService;
        }

        public async Task<IActionResult> Index(string? id)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return RedirectToAction("Login", "Account");

            var targetId = id ?? currentUser.Id;
            var targetUser = await _userManager.FindByIdAsync(targetId);
            if (targetUser == null) return NotFound();

            bool isFriend = false;
            bool hasPendingRequest = false;
            bool requestSentByMe = false;
            int friendRequestId = 0;

            if (targetId != currentUser.Id)
            {
                isFriend = await _friendService.AreFriendsAsync(currentUser.Id, targetId);

                if (!isFriend)
                {
                    var pendingRequests = await _friendService.GetPendingRequestsAsync(currentUser.Id);
                    var sentRequest = pendingRequests.FirstOrDefault(r => r.SenderId == targetId);

                    if (sentRequest != null)
                    {
                        hasPendingRequest = true;
                        requestSentByMe = false;
                        friendRequestId = sentRequest.Id;
                    }
                    else
                    {
                        var myRequestId = await _friendService.GetFriendRequestIdAsync(currentUser.Id, targetId);
                        if (myRequestId > 0)
                        {
                            hasPendingRequest = true;
                            requestSentByMe = true;
                            friendRequestId = myRequestId;
                        }
                    }
                }
            }

            var friends = await _friendService.GetFriendsAsync(targetId);
            var posts = await _postService.GetUserPostsAsync(targetId, currentUser.Id);

            var vm = new ProfileViewModel
            {
                Id = targetUser.Id,
                FirstName = targetUser.FirstName,
                LastName = targetUser.LastName,
                Email = targetUser.Email ?? string.Empty,
                DateOfBirth = targetUser.DateOfBirth,
                Gender = targetUser.Gender,
                Bio = targetUser.Bio,
                ProfilePicture = targetUser.ProfilePicture,
                CreatedAt = targetUser.CreatedAt,
                IsFriend = isFriend,
                HasPendingRequest = hasPendingRequest,
                RequestSentByMe = requestSentByMe,
                FriendRequestId = friendRequestId,
                TotalPosts = posts.Count,
                TotalFriends = friends.Count,
                Posts = posts,
                Friends = friends
            };

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> Edit()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            var vm = new EditProfileViewModel
            {
                FirstName = user.FirstName,
                LastName = user.LastName,
                DateOfBirth = user.DateOfBirth,
                Gender = user.Gender,
                Bio = user.Bio,
                ExistingProfilePicture = user.ProfilePicture
            };

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(EditProfileViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            user.FirstName = model.FirstName;
            user.LastName = model.LastName;
            user.DateOfBirth = model.DateOfBirth;
            user.Gender = model.Gender;
            user.Bio = model.Bio;

            if (model.ProfilePictureFile != null)
            {
                _fileService.DeleteProfilePicture(user.ProfilePicture);
                var fileName = await _fileService.SaveProfilePictureAsync(model.ProfilePictureFile);
                if (fileName != null) user.ProfilePicture = fileName;
            }

            await _userManager.UpdateAsync(user);
            TempData["Success"] = "Profile updated successfully";
            return RedirectToAction("Index");
        }
    }
}